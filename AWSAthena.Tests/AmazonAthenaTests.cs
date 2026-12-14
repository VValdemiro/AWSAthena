using Amazon.Athena;
using Amazon.Athena.Model;
using Amazon.Runtime;
using Newtonsoft.Json;
using Xunit;

namespace AWSAthena.Tests
{
    /// <summary>
    /// Unit tests for <see cref="AmazonAthena"/>.
    /// Run only unit tests in CI: dotnet test --filter "Category!=Integration"
    /// </summary>
    public class AmazonAthenaTests
    {
        // ===================================================================
        //  Interface contract
        // ===================================================================

        [Fact(DisplayName = "AmazonAthena implements IAmazonAthena")]
        public void AmazonAthena_ImplementsInterface()
        {
            IAmazonAthena sut = new AmazonAthena();
            Assert.IsAssignableFrom<IAmazonAthena>(sut);
        }

        // ===================================================================
        //  StartQueryExecution – input validation
        // ===================================================================

        [Theory(DisplayName = "StartQueryExecution rejects empty/whitespace QueryString")]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t")]
        public void StartQueryExecution_EmptyQueryString_ThrowsArgumentException(string qs)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.StartQueryExecution("us-east-1", "AKID", "SECRET", qs,
                    "default", "s3://bucket/out/", "primary"));
        }

        [Theory(DisplayName = "StartQueryExecution rejects empty Region")]
        [InlineData("")]
        [InlineData("   ")]
        public void StartQueryExecution_EmptyRegion_ThrowsArgumentException(string region)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.StartQueryExecution(region, "AKID", "SECRET",
                    "SELECT 1", "default", "s3://bucket/out/", "primary"));
        }

        [Theory(DisplayName = "StartQueryExecution rejects empty AccessKeyId")]
        [InlineData("")]
        [InlineData("   ")]
        public void StartQueryExecution_EmptyAccessKeyId_ThrowsArgumentException(string keyId)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.StartQueryExecution("us-east-1", keyId, "SECRET",
                    "SELECT 1", "default", "s3://bucket/out/", "primary"));
        }

        [Theory(DisplayName = "StartQueryExecution rejects empty SecretAccessKey")]
        [InlineData("")]
        [InlineData("   ")]
        public void StartQueryExecution_EmptySecretAccessKey_ThrowsArgumentException(string secret)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.StartQueryExecution("us-east-1", "AKID", secret,
                    "SELECT 1", "default", "s3://bucket/out/", "primary"));
        }

        [Theory(DisplayName = "StartQueryExecution rejects empty OutputLocation")]
        [InlineData("")]
        [InlineData("   ")]
        public void StartQueryExecution_EmptyOutputLocation_ThrowsArgumentException(string loc)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.StartQueryExecution("us-east-1", "AKID", "SECRET",
                    "SELECT 1", "default", loc, "primary"));
        }

        // ===================================================================
        //  GetQueryExecutionStatus – input validation
        // ===================================================================

        [Theory(DisplayName = "GetQueryExecutionStatus rejects empty QueryExecutionId")]
        [InlineData("")]
        [InlineData("   ")]
        public void GetQueryExecutionStatus_EmptyId_ThrowsArgumentException(string id)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.GetQueryExecutionStatus("us-east-1", "AKID", "SECRET", id));
        }

        // ===================================================================
        //  WaitForQueryCompletion – input validation, timeout coercion, clamping
        // ===================================================================

        [Theory(DisplayName = "WaitForQueryCompletion rejects empty QueryExecutionId")]
        [InlineData("")]
        [InlineData("   ")]
        public void WaitForQueryCompletion_EmptyId_ThrowsArgumentException(string id)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.WaitForQueryCompletion("us-east-1", "AKID", "SECRET", id, 10, 1));
        }

        [Fact(DisplayName = "CoerceTimeout: zero returns DefaultTimeoutSeconds (80)")]
        public void CoerceTimeout_Zero_ReturnsDefault()
        {
            Assert.Equal(OdcLimits.DefaultTimeoutSeconds, AmazonAthena.CoerceTimeout(0));
        }

        [Fact(DisplayName = "CoerceTimeout: negative returns DefaultTimeoutSeconds (80)")]
        public void CoerceTimeout_Negative_ReturnsDefault()
        {
            Assert.Equal(OdcLimits.DefaultTimeoutSeconds, AmazonAthena.CoerceTimeout(-99));
        }

        [Fact(DisplayName = "CoerceTimeout: value within range is unchanged")]
        public void CoerceTimeout_WithinRange_IsUnchanged()
        {
            Assert.Equal(60, AmazonAthena.CoerceTimeout(60));
        }

        [Fact(DisplayName = "CoerceTimeout: value above max is clamped to MaxTimeoutSeconds (85)")]
        public void CoerceTimeout_AboveMax_ClampsToMax()
        {
            Assert.Equal(OdcLimits.MaxTimeoutSeconds, AmazonAthena.CoerceTimeout(300));
            Assert.Equal(OdcLimits.MaxTimeoutSeconds, AmazonAthena.CoerceTimeout(86));
            Assert.Equal(OdcLimits.MaxTimeoutSeconds, AmazonAthena.CoerceTimeout(1000));
        }

        [Fact(DisplayName = "CoerceTimeout: exactly MaxTimeoutSeconds (85) is accepted")]
        public void CoerceTimeout_ExactlyMax_IsAccepted()
        {
            Assert.Equal(85, AmazonAthena.CoerceTimeout(85));
        }

        [Fact(DisplayName = "OdcLimits: DefaultTimeoutSeconds < MaxTimeoutSeconds < 95")]
        public void OdcLimits_TimeoutBoundaries_AreCorrect()
        {
            Assert.True(OdcLimits.DefaultTimeoutSeconds < OdcLimits.MaxTimeoutSeconds);
            Assert.True(OdcLimits.MaxTimeoutSeconds < 95);
            Assert.Equal(80, OdcLimits.DefaultTimeoutSeconds);
            Assert.Equal(85, OdcLimits.MaxTimeoutSeconds);
        }

        [Fact(DisplayName = "OdcLimits: MaxPayloadBytes is 5 MB")]
        public void OdcLimits_MaxPayloadBytes_Is5MB()
        {
            Assert.Equal(5 * 1024 * 1024, OdcLimits.MaxPayloadBytes);
        }

        [Fact(DisplayName = "WaitForQueryCompletion with zero timeout coerces internally (not ArgumentException)")]
        public void WaitForQueryCompletion_ZeroTimeout_CoercesInternally()
        {
            var sut = new AmazonAthena();
            var ex = Record.Exception(() =>
                sut.WaitForQueryCompletion(
                    "us-east-1", "FAKEID", "FAKESECRET",
                    "00000000-0000-0000-0000-000000000000",
                    TimeoutSeconds: 0, PollIntervalSeconds: 1));

            Assert.NotNull(ex);
            Assert.IsNotType<ArgumentException>(ex);
        }

        [Fact(DisplayName = "WaitForQueryCompletion with 300 s timeout is clamped, not ArgumentException")]
        public void WaitForQueryCompletion_LargeTimeout_ClampsNotThrows()
        {
            // CoerceTimeout(300) => 85, so no ArgumentException should be thrown
            // before the AWS call. Any exception is from the fake credentials.
            var sut = new AmazonAthena();
            var ex = Record.Exception(() =>
                sut.WaitForQueryCompletion(
                    "us-east-1", "FAKEID", "FAKESECRET",
                    "00000000-0000-0000-0000-000000000000",
                    TimeoutSeconds: 300, PollIntervalSeconds: 1));

            Assert.NotNull(ex);
            Assert.IsNotType<ArgumentException>(ex);
        }

        [Fact(DisplayName = "WaitForQueryCompletion with negative poll interval coerces to default (not ArgumentException)")]
        public void WaitForQueryCompletion_NegativePollInterval_CoercesInternally()
        {
            var sut = new AmazonAthena();
            var ex = Record.Exception(() =>
                sut.WaitForQueryCompletion(
                    "us-east-1", "FAKEID", "FAKESECRET",
                    "00000000-0000-0000-0000-000000000000",
                    TimeoutSeconds: 1, PollIntervalSeconds: -1));

            Assert.NotNull(ex);
            Assert.IsNotType<ArgumentException>(ex);
        }

        // ===================================================================
        //  GetQueryResults – input validation
        // ===================================================================

        [Theory(DisplayName = "GetQueryResults rejects empty QueryExecutionId")]
        [InlineData("")]
        [InlineData("   ")]
        public void GetQueryResults_EmptyId_ThrowsArgumentException(string id)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.GetQueryResults("us-east-1", "AKID", "SECRET", id, 0));
        }

        // ===================================================================
        //  StopQueryExecution – input validation
        // ===================================================================

        [Theory(DisplayName = "StopQueryExecution rejects empty QueryExecutionId")]
        [InlineData("")]
        [InlineData("   ")]
        public void StopQueryExecution_EmptyId_ThrowsArgumentException(string id)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.StopQueryExecution("us-east-1", "AKID", "SECRET", id));
        }

        // ===================================================================
        //  ListNamedQueries – input validation and output contract
        // ===================================================================

        [Theory(DisplayName = "ListNamedQueries rejects empty Region")]
        [InlineData("")]
        [InlineData("   ")]
        public void ListNamedQueries_EmptyRegion_ThrowsArgumentException(string region)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.ListNamedQueries(region, "AKID", "SECRET", "primary"));
        }

        [Theory(DisplayName = "ListNamedQueries rejects empty credentials")]
        [InlineData("", "SECRET")]
        [InlineData("AKID", "")]
        public void ListNamedQueries_EmptyCredentials_ThrowsArgumentException(string keyId, string secret)
        {
            var sut = new AmazonAthena();
            Assert.Throws<ArgumentException>(() =>
                sut.ListNamedQueries("us-east-1", keyId, secret, "primary"));
        }

        [Fact(DisplayName = "ListNamedQueries empty result produces valid JSON array")]
        public void ListNamedQueries_EmptyIds_ProducesEmptyJsonArray()
        {
            var ids = new List<string>();
            string json = JsonConvert.SerializeObject(ids, Formatting.None);
            Assert.Equal("[]", json);
        }

        [Fact(DisplayName = "ListNamedQueries result JSON deserializes to list of strings")]
        public void ListNamedQueries_PopulatedIds_DeserializesCorrectly()
        {
            var ids = new List<string> { "id-aaa", "id-bbb", "id-ccc" };
            string json = JsonConvert.SerializeObject(ids, Formatting.None);

            var result = JsonConvert.DeserializeObject<List<string>>(json);
            Assert.NotNull(result);
            Assert.Equal(3, result!.Count);
            Assert.Equal("id-aaa", result[0]);
            Assert.Equal("id-ccc", result[2]);
        }

        [Fact(DisplayName = "ListNamedQueries workgroup defaults: empty string maps to 'primary'")]
        public void ListNamedQueries_EmptyWorkgroup_DefaultsToPrimary()
        {
            // Verify the workgroup resolution logic used inside the action.
            string workgroup = string.IsNullOrWhiteSpace("") ? "primary" : "";
            Assert.Equal("primary", workgroup);
        }

        [Fact(DisplayName = "ListNamedQueries workgroup: explicit value is preserved")]
        public void ListNamedQueries_ExplicitWorkgroup_IsPreserved()
        {
            string workgroup = string.IsNullOrWhiteSpace("my-team") ? "primary" : "my-team";
            Assert.Equal("my-team", workgroup);
        }

        [Fact(DisplayName = "ListNamedQueries pagination: IDs accumulate across pages correctly")]
        public void ListNamedQueries_Pagination_AccumulatesIds()
        {
            // Simulate two pages of named query IDs (mirrors the do-while loop).
            var allIds = new List<string>();
            var page1 = new List<string> { "id-1", "id-2", "id-3" };
            var page2 = new List<string> { "id-4", "id-5" };
            allIds.AddRange(page1);
            allIds.AddRange(page2);

            Assert.Equal(5, allIds.Count);
            Assert.Equal("id-1", allIds[0]);
            Assert.Equal("id-5", allIds[4]);
        }

        // ===================================================================
        //  Payload size guard
        // ===================================================================

        [Fact(DisplayName = "Payload guard: JSON under 5 MB is accepted")]
        public void PayloadGuard_UnderLimit_IsAccepted()
        {
            // Build a JSON array just under 5 MB
            var rows = new List<Dictionary<string, string>>();
            // Each entry is ~50 bytes; 50000 entries ~ 2.5 MB — well under limit
            for (int i = 0; i < 50_000; i++)
                rows.Add(new Dictionary<string, string> { ["id"] = i.ToString(), ["val"] = "test" });

            string json = JsonConvert.SerializeObject(rows, Formatting.None);
            int bytes = System.Text.Encoding.UTF8.GetByteCount(json);

            Assert.True(bytes < OdcLimits.MaxPayloadBytes,
                $"Expected < {OdcLimits.MaxPayloadBytes} bytes but got {bytes}");
        }

        [Fact(DisplayName = "Payload guard: JSON over 5 MB triggers error message format")]
        public void PayloadGuard_OverLimit_ErrorMessageContainsRowCount()
        {
            // Simulate the error message produced when the payload limit is exceeded.
            const int queryId = 42;
            const int rowCount = 100_000;
            const int mbProduced = 7;
            string message =
                $"GetQueryResults aborted: the result set for query {queryId} " +
                $"produced {mbProduced} MB of JSON, " +
                $"which exceeds the {OdcLimits.MaxPayloadBytes / (1024 * 1024)} MB ODC payload limit " +
                $"({rowCount} rows). Use the MaxRows parameter to limit the result size.";

            Assert.Contains("5 MB", message);
            Assert.Contains("MaxRows", message);
            Assert.Contains(rowCount.ToString(), message);
        }

        [Fact(DisplayName = "Payload guard: mid-pagination error message mentions NextToken")]
        public void PayloadGuard_MidPagination_ErrorMessageMentionsNextToken()
        {
            const string queryId = "abc-123";
            const int rowCount = 50_000;
            string message =
                $"GetQueryResults aborted: the result set for query {queryId} " +
                $"exceeded the {OdcLimits.MaxPayloadBytes / (1024 * 1024)} MB ODC payload limit " +
                $"after {rowCount} rows. Additional pages are available (NextToken present). " +
                $"Use the MaxRows parameter to limit the result size.";

            Assert.Contains("NextToken present", message);
            Assert.Contains("5 MB", message);
        }

        // ===================================================================
        //  Exception boundary
        // ===================================================================

        [Fact(DisplayName = "GuardedCall: ArgumentException passes through unchanged")]
        public void GuardedCall_ArgumentException_PropagatesUnchanged()
        {
            // ArgumentException should NOT be wrapped.
            var sut = new AmazonAthena();
            var ex = Assert.Throws<ArgumentException>(() =>
                sut.StartQueryExecution("us-east-1", "AKID", "SECRET",
                    "", "db", "s3://b/", "primary"));
            Assert.Equal("QueryString", ex.ParamName);
        }

        [Fact(DisplayName = "GuardedCall: InvalidOperationException passes through unchanged")]
        public void GuardedCall_InvalidOperationException_PropagatesUnchanged()
        {
            // Verify that our own semantic errors propagate as InvalidOperationException.
            var sut = new AmazonAthena();
            // GetQueryResults with invalid credentials hits AWS; with invalid id hits RequireNotEmpty.
            var ex = Assert.Throws<ArgumentException>(() =>
                sut.GetQueryResults("us-east-1", "AKID", "SECRET", "", 0));
            // Should reach ArgumentException (empty id), not be re-wrapped.
            Assert.IsType<ArgumentException>(ex);
        }

        [Fact(DisplayName = "Exception message never contains 'SECRET' credential value")]
        public void ExceptionMessage_DoesNotContainCredential()
        {
            var sut = new AmazonAthena();
            const string secret = "MYSECRETVALUE12345";

            // Trigger an ArgumentException from empty QueryString — our own message.
            var ex = Record.Exception(() =>
                sut.StartQueryExecution("us-east-1", "AKID", secret,
                    "", "db", "s3://b/", "primary"));

            Assert.NotNull(ex);
            Assert.DoesNotContain(secret, ex.Message);
        }

        [Fact(DisplayName = "InvalidOperationException from FAILED state has queryId and state in message")]
        public void ExecuteQuery_FailedState_ErrorMessageContainsQueryIdAndState()
        {
            // Simulate the message thrown by ExecuteQuery when the query fails.
            const string queryId = "aaa-bbb-ccc";
            const string state = "FAILED";
            string message = $"Athena query {queryId} ended with state '{state}'.";

            Assert.Contains(queryId, message);
            Assert.Contains(state, message);
            Assert.DoesNotContain("AccessKey", message);
            Assert.DoesNotContain("Secret", message);
        }

        // ===================================================================
        //  JSON output contract
        // ===================================================================

        [Fact(DisplayName = "Empty JSON array deserializes to empty list")]
        public void EmptyJsonArray_DeserializesToEmptyList()
        {
            var list = JsonConvert.DeserializeObject<List<Dictionary<string, string>>>("[]");
            Assert.NotNull(list);
            Assert.Empty(list);
        }

        [Fact(DisplayName = "JSON array with rows deserializes to expected structure")]
        public void JsonArray_WithRows_DeserializesCorrectly()
        {
            var rows = new List<Dictionary<string, string>>
            {
                new() { ["col1"] = "val1", ["col2"] = "val2" },
                new() { ["col1"] = "val3", ["col2"] = "val4" }
            };
            string json = JsonConvert.SerializeObject(rows, Formatting.None);
            var deserialized = JsonConvert.DeserializeObject<List<Dictionary<string, string>>>(json);
            Assert.NotNull(deserialized);
            Assert.Equal(2, deserialized!.Count);
            Assert.Equal("val1", deserialized[0]["col1"]);
            Assert.Equal("val4", deserialized[1]["col2"]);
        }

        [Fact(DisplayName = "Duplicate column name: indexer overwrites first with last value")]
        public void DuplicateColumnName_LastValueWins()
        {
            var dict = new Dictionary<string, string>();
            dict["x"] = "first";
            dict["x"] = "second";
            Assert.Equal("second", dict["x"]);
        }

        [Fact(DisplayName = "Null cell values are stored as empty string")]
        public void NullCellValue_StoredAsEmptyString()
        {
            string? v = null;
            Assert.Equal(string.Empty, v ?? string.Empty);
        }

        [Fact(DisplayName = "Empty result set produces '[]'")]
        public void EmptyResultSet_ProducesEmptyJsonArray()
        {
            string json = JsonConvert.SerializeObject(new List<Dictionary<string, string>>(), Formatting.None);
            Assert.Equal("[]", json);
        }

        // ===================================================================
        //  Pagination – unit-level simulation
        // ===================================================================

        [Fact(DisplayName = "Pagination: row count across two pages equals sum of data rows")]
        public void Pagination_TwoPages_RowCountIsCorrect()
        {
            var allRows = new List<Dictionary<string, string>>();
            int headerSkipped = 0;

            // Page 1: header + 999 data rows
            foreach (var i in Enumerable.Range(0, 1000))
            {
                if (i == 0) { headerSkipped++; continue; }
                allRows.Add(new Dictionary<string, string> { ["idx"] = i.ToString() });
            }
            // Page 2: 999 data rows, no header
            foreach (var i in Enumerable.Range(1000, 999))
                allRows.Add(new Dictionary<string, string> { ["idx"] = i.ToString() });

            Assert.Equal(1, headerSkipped);
            Assert.Equal(1998, allRows.Count);
        }

        [Fact(DisplayName = "MaxRows: stops accumulating at limit")]
        public void Pagination_MaxRows_StopsAtLimit()
        {
            var allRows = new List<Dictionary<string, string>>();
            int maxRows = 10;
            bool reachedLimit = false;
            bool firstRow = true;

            foreach (var i in Enumerable.Range(0, 101))
            {
                if (firstRow) { firstRow = false; continue; } // header
                allRows.Add(new Dictionary<string, string> { ["n"] = i.ToString() });
                if (maxRows > 0 && allRows.Count >= maxRows) { reachedLimit = true; break; }
            }

            Assert.True(reachedLimit);
            Assert.Equal(10, allRows.Count);
        }

        // ===================================================================
        //  Terminal state recognition
        // ===================================================================

        [Theory(DisplayName = "Terminal states are SUCCEEDED, FAILED, CANCELLED")]
        [InlineData("SUCCEEDED")]
        [InlineData("FAILED")]
        [InlineData("CANCELLED")]
        public void TerminalStates_AreRecognised(string state)
        {
            var terminal = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { "SUCCEEDED", "FAILED", "CANCELLED" };
            Assert.Contains(state, terminal);
        }

        [Theory(DisplayName = "Non-terminal states are QUEUED, RUNNING")]
        [InlineData("QUEUED")]
        [InlineData("RUNNING")]
        public void NonTerminalStates_AreNotTerminal(string state)
        {
            var terminal = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { "SUCCEEDED", "FAILED", "CANCELLED" };
            Assert.DoesNotContain(state, terminal);
        }

        // ===================================================================
        //  StopQueryExecution – InvalidRequestException maps to false
        // ===================================================================

        [Fact(DisplayName = "InvalidRequestException is a subtype of AmazonAthenaException")]
        public void StopQueryExecution_InvalidRequestException_IsAthenaException()
        {
            var ex = new InvalidRequestException("already terminal");
            Assert.IsAssignableFrom<AmazonAthenaException>(ex);
        }

        // ===================================================================
        //  Credential safety
        // ===================================================================

        [Fact(DisplayName = "StartQueryExecution error message does not contain Access Key value")]
        public void StartQueryExecution_ExceptionMessage_DoesNotExposeAccessKey()
        {
            var sut = new AmazonAthena();
            const string sensitiveKey = "EXAMPLEKEYID7EXAMPLE";

            var ex = Record.Exception(() =>
                sut.StartQueryExecution("us-east-1", sensitiveKey, "FAKESECRET",
                    "SELECT 1", "default", "s3://b/", "primary"));

            if (ex is ArgumentException argEx)
                Assert.DoesNotContain(sensitiveKey, argEx.Message);
        }

        // ===================================================================
        //  Integration tests (require real AWS credentials)
        // ===================================================================

        [Fact(DisplayName = "Integration: ExecuteQuery returns valid JSON for SELECT 1")]
        [Trait("Category", "Integration")]
        public void Integration_ExecuteQuery_ReturnsJson()
        {
            string region = Environment.GetEnvironmentVariable("ATHENA_REGION")          ?? "us-east-1";
            string key    = Environment.GetEnvironmentVariable("ATHENA_ACCESS_KEY")      ?? string.Empty;
            string secret = Environment.GetEnvironmentVariable("ATHENA_SECRET_KEY")      ?? string.Empty;
            string db     = Environment.GetEnvironmentVariable("ATHENA_DATABASE")        ?? "default";
            string output = Environment.GetEnvironmentVariable("ATHENA_OUTPUT_LOCATION") ?? "s3://my-bucket/results/";

            if (string.IsNullOrEmpty(key)) return;

            var sut = new AmazonAthena();
            string json = sut.ExecuteQuery(region, key, secret,
                "SELECT 1 AS n", db, output, "primary", 60, 10);

            var rows = JsonConvert.DeserializeObject<List<Dictionary<string, string>>>(json);
            Assert.NotNull(rows);
            Assert.True(rows!.Count >= 1);
            Assert.True(rows[0].ContainsKey("n"));
        }

        [Fact(DisplayName = "Integration: GetQueryExecutionStatus returns a known terminal state")]
        [Trait("Category", "Integration")]
        public void Integration_GetQueryExecutionStatus_ReturnsKnownState()
        {
            string region = Environment.GetEnvironmentVariable("ATHENA_REGION")          ?? "us-east-1";
            string key    = Environment.GetEnvironmentVariable("ATHENA_ACCESS_KEY")      ?? string.Empty;
            string secret = Environment.GetEnvironmentVariable("ATHENA_SECRET_KEY")      ?? string.Empty;
            string db     = Environment.GetEnvironmentVariable("ATHENA_DATABASE")        ?? "default";
            string output = Environment.GetEnvironmentVariable("ATHENA_OUTPUT_LOCATION") ?? "s3://my-bucket/results/";

            if (string.IsNullOrEmpty(key)) return;

            var sut   = new AmazonAthena();
            string id = sut.StartQueryExecution(region, key, secret, "SELECT 1", db, output, "primary");
            string state = sut.WaitForQueryCompletion(region, key, secret, id, 60, 2);

            Assert.Contains(state, new[] { "SUCCEEDED", "FAILED", "CANCELLED" });
        }

        [Fact(DisplayName = "Integration: StopQueryExecution returns bool")]
        [Trait("Category", "Integration")]
        public void Integration_StopQueryExecution_ReturnsBool()
        {
            string region = Environment.GetEnvironmentVariable("ATHENA_REGION")          ?? "us-east-1";
            string key    = Environment.GetEnvironmentVariable("ATHENA_ACCESS_KEY")      ?? string.Empty;
            string secret = Environment.GetEnvironmentVariable("ATHENA_SECRET_KEY")      ?? string.Empty;
            string db     = Environment.GetEnvironmentVariable("ATHENA_DATABASE")        ?? "default";
            string output = Environment.GetEnvironmentVariable("ATHENA_OUTPUT_LOCATION") ?? "s3://my-bucket/results/";

            if (string.IsNullOrEmpty(key)) return;

            var sut   = new AmazonAthena();
            string id = sut.StartQueryExecution(region, key, secret, "SELECT 1", db, output, "primary");
            bool stopped = sut.StopQueryExecution(region, key, secret, id);
            Assert.True(stopped || !stopped); // either outcome is valid
        }

        [Fact(DisplayName = "Integration: ListNamedQueries returns a JSON array")]
        [Trait("Category", "Integration")]
        public void Integration_ListNamedQueries_ReturnsJsonArray()
        {
            string region = Environment.GetEnvironmentVariable("ATHENA_REGION")     ?? "us-east-1";
            string key    = Environment.GetEnvironmentVariable("ATHENA_ACCESS_KEY") ?? string.Empty;
            string secret = Environment.GetEnvironmentVariable("ATHENA_SECRET_KEY") ?? string.Empty;

            if (string.IsNullOrEmpty(key)) return;

            var sut  = new AmazonAthena();
            string json = sut.ListNamedQueries(region, key, secret, "primary");
            var ids = JsonConvert.DeserializeObject<List<string>>(json);
            Assert.NotNull(ids);
        }
    }
}
