using Amazon;
using Amazon.Athena;
using Amazon.Athena.Model;
using Amazon.Runtime;
using Newtonsoft.Json;

namespace AWSAthena
{
    // ======================================================================
    //  ODC runtime constraints
    //  ODC custom code actions have a hard 95-second execution limit and a
    //  5.5 MB payload limit. These constants define the safe working budgets
    //  applied throughout this library.
    // ======================================================================
    internal static class OdcLimits
    {
        /// <summary>
        /// Maximum timeout accepted by WaitForQueryCompletion and ExecuteQuery.
        /// Set 10 seconds below the ODC hard 95-second action limit to leave
        /// room for AWS API latency and serialization overhead.
        /// </summary>
        public const int MaxTimeoutSeconds = 85;

        /// <summary>
        /// Default timeout when the caller passes 0 or a negative value.
        /// Chosen to be well inside the ODC limit while giving Athena enough
        /// time for typical analytical queries.
        /// </summary>
        public const int DefaultTimeoutSeconds = 80;

        /// <summary>
        /// Default polling interval for WaitForQueryCompletion (seconds).
        /// </summary>
        public const int DefaultPollIntervalSeconds = 5;

        /// <summary>
        /// Conservative JSON payload ceiling (5 MB).
        /// The ODC hard limit is 5.5 MB; we stop 0.5 MB early to account for
        /// JSON envelope overhead added by the ODC runtime layer.
        /// </summary>
        public const int MaxPayloadBytes = 5 * 1024 * 1024; // 5 MB
    }

    /// <summary>
    /// Implementation of <see cref="IAmazonAthena"/> for the OutSystems Developer Cloud
    /// External Library runtime. All public methods map 1-to-1 to ODC actions.
    ///
    /// ODC action timeout: ODC enforces a 95-second hard limit per action call.
    /// WaitForQueryCompletion and ExecuteQuery cap TimeoutSeconds at 85 s to leave
    /// headroom for AWS latency. For queries expected to run longer, use the async
    /// pattern: StartQueryExecution, then poll GetQueryExecutionStatus from ODC
    /// logic before calling GetQueryResults.
    ///
    /// ODC payload limit: GetQueryResults caps the JSON response at 5 MB.
    /// Use MaxRows to bound result size for large data sets.
    /// </summary>
    public class AmazonAthena : IAmazonAthena
    {
        // ------------------------------------------------------------------ //
        //  Terminal states
        // ------------------------------------------------------------------ //

        private static readonly HashSet<string> TerminalStates =
            new(StringComparer.OrdinalIgnoreCase) { "SUCCEEDED", "FAILED", "CANCELLED" };

        // ------------------------------------------------------------------ //
        //  Factory helper — credentials never stored; client disposed after use
        // ------------------------------------------------------------------ //

        private static AmazonAthenaClient CreateClient(string region, string accessKeyId, string secretAccessKey)
        {
            var credentials = new BasicAWSCredentials(accessKeyId, secretAccessKey);
            var regionEndpoint = RegionEndpoint.GetBySystemName(region);
            return new AmazonAthenaClient(credentials, regionEndpoint);
        }

        // ------------------------------------------------------------------ //
        //  Input validation helpers
        // ------------------------------------------------------------------ //

        private static void RequireNotEmpty(string value, string paramName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"{paramName} must not be empty.", paramName);
        }

        private static void RequireCredentials(string region, string accessKeyId, string secretAccessKey)
        {
            RequireNotEmpty(region, nameof(region));
            RequireNotEmpty(accessKeyId, nameof(accessKeyId));
            RequireNotEmpty(secretAccessKey, nameof(secretAccessKey));
        }

        // ------------------------------------------------------------------ //
        //  Timeout coercion with ODC hard cap
        // ------------------------------------------------------------------ //

        /// <summary>
        /// Applies default and maximum timeout rules.
        /// 0 or negative → DefaultTimeoutSeconds.
        /// Any value above MaxTimeoutSeconds is clamped to MaxTimeoutSeconds.
        /// </summary>
        internal static int CoerceTimeout(int requested)
        {
            if (requested <= 0)
                return OdcLimits.DefaultTimeoutSeconds;
            return Math.Min(requested, OdcLimits.MaxTimeoutSeconds);
        }

        // ------------------------------------------------------------------ //
        //  Exception boundary wrapper
        //  Converts any unexpected exception to a safe InvalidOperationException
        //  that never leaks stack traces or credential values.
        //  ArgumentException is re-thrown as-is (caller-side validation error).
        // ------------------------------------------------------------------ //

        private static T GuardedCall<T>(string actionName, Func<T> body)
        {
            try
            {
                return body();
            }
            catch (ArgumentException)
            {
                throw; // propagate input-validation errors unchanged
            }
            catch (InvalidOperationException)
            {
                throw; // propagate our own semantic errors unchanged
            }
            catch (TimeoutException)
            {
                throw; // propagate timeout errors unchanged
            }
            catch (AmazonServiceException ex)
            {
                // Surface AWS error code and message; never surface the request
                // details that might contain credentials.
                throw new InvalidOperationException(
                    $"{actionName} failed: AWS error '{ex.ErrorCode}' - {ex.Message.Split('\n')[0]}",
                    ex);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"{actionName} failed with an unexpected error: {ex.GetType().Name} - {ex.Message.Split('\n')[0]}",
                    ex);
            }
        }

        // ------------------------------------------------------------------ //
        //  StartQueryExecution
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string StartQueryExecution(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string QueryString,
            string Database,
            string OutputLocation,
            string WorkGroup)
        {
            RequireCredentials(Region, AccessKeyId, SecretAccessKey);
            RequireNotEmpty(QueryString, nameof(QueryString));
            RequireNotEmpty(OutputLocation, nameof(OutputLocation));

            return GuardedCall(nameof(StartQueryExecution), () =>
            {
                using var client = CreateClient(Region, AccessKeyId, SecretAccessKey);

                var request = new StartQueryExecutionRequest
                {
                    QueryString = QueryString,
                    QueryExecutionContext = new QueryExecutionContext
                    {
                        Database = string.IsNullOrWhiteSpace(Database) ? null : Database
                    },
                    ResultConfiguration = new ResultConfiguration
                    {
                        OutputLocation = OutputLocation
                    },
                    WorkGroup = string.IsNullOrWhiteSpace(WorkGroup) ? "primary" : WorkGroup
                };

                var response = client.StartQueryExecutionAsync(request).GetAwaiter().GetResult();
                return response.QueryExecutionId;
            });
        }

        // ------------------------------------------------------------------ //
        //  GetQueryExecutionStatus
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string GetQueryExecutionStatus(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string QueryExecutionId)
        {
            RequireCredentials(Region, AccessKeyId, SecretAccessKey);
            RequireNotEmpty(QueryExecutionId, nameof(QueryExecutionId));

            return GuardedCall(nameof(GetQueryExecutionStatus), () =>
            {
                using var client = CreateClient(Region, AccessKeyId, SecretAccessKey);
                var response = client.GetQueryExecutionAsync(new GetQueryExecutionRequest
                {
                    QueryExecutionId = QueryExecutionId
                }).GetAwaiter().GetResult();

                return response.QueryExecution.Status.State.Value;
            });
        }

        // ------------------------------------------------------------------ //
        //  WaitForQueryCompletion
        //
        //  ODC timeout note:
        //  TimeoutSeconds is clamped to OdcLimits.MaxTimeoutSeconds (85 s).
        //  For long-running queries, use the async pattern instead:
        //    StartQueryExecution → poll GetQueryExecutionStatus in ODC logic
        //    → GetQueryResults once SUCCEEDED.
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string WaitForQueryCompletion(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string QueryExecutionId,
            int TimeoutSeconds,
            int PollIntervalSeconds)
        {
            RequireCredentials(Region, AccessKeyId, SecretAccessKey);
            RequireNotEmpty(QueryExecutionId, nameof(QueryExecutionId));

            int timeout      = CoerceTimeout(TimeoutSeconds);
            int pollInterval = PollIntervalSeconds <= 0 ? OdcLimits.DefaultPollIntervalSeconds : PollIntervalSeconds;

            return GuardedCall(nameof(WaitForQueryCompletion), () =>
            {
                using var client = CreateClient(Region, AccessKeyId, SecretAccessKey);
                var deadline = DateTime.UtcNow.AddSeconds(timeout);

                while (DateTime.UtcNow < deadline)
                {
                    var response = client.GetQueryExecutionAsync(new GetQueryExecutionRequest
                    {
                        QueryExecutionId = QueryExecutionId
                    }).GetAwaiter().GetResult();

                    string state = response.QueryExecution.Status.State.Value;

                    if (TerminalStates.Contains(state))
                        return state;

                    Thread.Sleep(TimeSpan.FromSeconds(pollInterval));
                }

                throw new TimeoutException(
                    $"Athena query {QueryExecutionId} did not reach a terminal state within {timeout} seconds.");
            });
        }

        // ------------------------------------------------------------------ //
        //  GetQueryResults
        //
        //  Pagination:
        //    Page 1, row 1 is the header row; subsequent pages contain data only.
        //    Null cell values → empty string.
        //    Duplicate column names: last value wins (Dictionary indexer).
        //    MaxRows=0 returns all rows; >0 stops after that many data rows.
        //
        //  Payload guard:
        //    The serialized JSON is measured after each page is appended.
        //    When the total size would exceed OdcLimits.MaxPayloadBytes (5 MB),
        //    the action throws InvalidOperationException with:
        //      - Row count delivered so far.
        //      - Whether more pages exist (NextToken present).
        //      - Recommendation to use MaxRows.
        //    JSON is never silently truncated.
        //
        //  State guard:
        //    Action verifies SUCCEEDED state before fetching results.
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string GetQueryResults(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string QueryExecutionId,
            int MaxRows)
        {
            RequireCredentials(Region, AccessKeyId, SecretAccessKey);
            RequireNotEmpty(QueryExecutionId, nameof(QueryExecutionId));

            return GuardedCall(nameof(GetQueryResults), () =>
            {
                using var client = CreateClient(Region, AccessKeyId, SecretAccessKey);

                // Guard: only valid on SUCCEEDED queries.
                var execResponse = client.GetQueryExecutionAsync(new GetQueryExecutionRequest
                {
                    QueryExecutionId = QueryExecutionId
                }).GetAwaiter().GetResult();

                string currentState = execResponse.QueryExecution.Status.State.Value;
                if (!string.Equals(currentState, "SUCCEEDED", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        $"Cannot retrieve results for query {QueryExecutionId}: " +
                        $"state is '{currentState}', expected 'SUCCEEDED'.");

                var rows      = new List<Dictionary<string, string>>();
                string? nextToken  = null;
                List<string>? headers   = null;
                bool firstPage   = true;
                bool reachedLimit = false;

                do
                {
                    var request = new GetQueryResultsRequest
                    {
                        QueryExecutionId = QueryExecutionId,
                        NextToken        = nextToken,
                        MaxResults       = 1000
                    };

                    var response = client.GetQueryResultsAsync(request).GetAwaiter().GetResult();

                    foreach (var row in response.ResultSet.Rows)
                    {
                        if (firstPage && headers == null)
                        {
                            headers   = row.Data.Select(d => d.VarCharValue ?? string.Empty).ToList();
                            firstPage = false;
                            continue;
                        }

                        var dict = new Dictionary<string, string>(headers?.Count ?? 0);
                        for (int i = 0; i < (headers?.Count ?? 0); i++)
                        {
                            string key   = headers![i];
                            string value = i < row.Data.Count
                                ? (row.Data[i].VarCharValue ?? string.Empty)
                                : string.Empty;
                            dict[key] = value;
                        }
                        rows.Add(dict);

                        if (MaxRows > 0 && rows.Count >= MaxRows)
                        {
                            reachedLimit = true;
                            break;
                        }
                    }

                    nextToken = response.NextToken;

                    // Payload size guard: measure after processing each page.
                    // Serialize speculatively; if the result would exceed the
                    // ODC payload limit, abort with a clear error rather than
                    // silently returning truncated or oversized data.
                    if (!reachedLimit && !string.IsNullOrEmpty(nextToken))
                    {
                        int estimatedBytes = System.Text.Encoding.UTF8.GetByteCount(
                            JsonConvert.SerializeObject(rows, Formatting.None));

                        if (estimatedBytes >= OdcLimits.MaxPayloadBytes)
                            throw new InvalidOperationException(
                                $"GetQueryResults aborted: the result set for query {QueryExecutionId} " +
                                $"exceeded the {OdcLimits.MaxPayloadBytes / (1024 * 1024)} MB ODC payload limit " +
                                $"after {rows.Count} rows. Additional pages are available (NextToken present). " +
                                $"Use the MaxRows parameter to limit the result size.");
                    }
                }
                while (!reachedLimit && !string.IsNullOrEmpty(nextToken));

                string json = JsonConvert.SerializeObject(rows, Formatting.None);

                // Final size check on the last (or only) page.
                int finalBytes = System.Text.Encoding.UTF8.GetByteCount(json);
                if (finalBytes > OdcLimits.MaxPayloadBytes)
                    throw new InvalidOperationException(
                        $"GetQueryResults aborted: the result set for query {QueryExecutionId} " +
                        $"produced {finalBytes / (1024 * 1024)} MB of JSON, " +
                        $"which exceeds the {OdcLimits.MaxPayloadBytes / (1024 * 1024)} MB ODC payload limit " +
                        $"({rows.Count} rows). Use the MaxRows parameter to limit the result size.");

                return json;
            });
        }

        // ------------------------------------------------------------------ //
        //  ExecuteQuery  (convenience: start + wait + results)
        //
        //  TimeoutSeconds is clamped to OdcLimits.MaxTimeoutSeconds (85 s).
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string ExecuteQuery(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string QueryString,
            string Database,
            string OutputLocation,
            string WorkGroup,
            int TimeoutSeconds,
            int MaxRows)
        {
            // Input validation and GuardedCall are handled inside each delegated method.
            int effectiveTimeout = CoerceTimeout(TimeoutSeconds);

            string queryExecutionId = StartQueryExecution(
                Region, AccessKeyId, SecretAccessKey,
                QueryString, Database, OutputLocation, WorkGroup);

            string finalState = WaitForQueryCompletion(
                Region, AccessKeyId, SecretAccessKey,
                queryExecutionId,
                effectiveTimeout,
                OdcLimits.DefaultPollIntervalSeconds);

            if (!string.Equals(finalState, "SUCCEEDED", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"Athena query {queryExecutionId} ended with state '{finalState}'.");

            return GetQueryResults(
                Region, AccessKeyId, SecretAccessKey,
                queryExecutionId, MaxRows);
        }

        // ------------------------------------------------------------------ //
        //  StopQueryExecution
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public bool StopQueryExecution(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string QueryExecutionId)
        {
            RequireCredentials(Region, AccessKeyId, SecretAccessKey);
            RequireNotEmpty(QueryExecutionId, nameof(QueryExecutionId));

            return GuardedCall(nameof(StopQueryExecution), () =>
            {
                try
                {
                    using var client = CreateClient(Region, AccessKeyId, SecretAccessKey);
                    client.StopQueryExecutionAsync(new StopQueryExecutionRequest
                    {
                        QueryExecutionId = QueryExecutionId
                    }).GetAwaiter().GetResult();
                    return true;
                }
                catch (InvalidRequestException)
                {
                    // Query already in a terminal state.
                    return false;
                }
            });
        }

        // ------------------------------------------------------------------ //
        //  ListNamedQueries
        //
        //  Paginates fully via NextToken. WorkGroup defaults to "primary".
        //  Returns a JSON array of named query ID strings.
        // ------------------------------------------------------------------ //

        /// <inheritdoc />
        public string ListNamedQueries(
            string Region,
            string AccessKeyId,
            string SecretAccessKey,
            string WorkGroup)
        {
            RequireCredentials(Region, AccessKeyId, SecretAccessKey);

            return GuardedCall(nameof(ListNamedQueries), () =>
            {
                using var client  = CreateClient(Region, AccessKeyId, SecretAccessKey);
                string workgroup  = string.IsNullOrWhiteSpace(WorkGroup) ? "primary" : WorkGroup;

                var ids        = new List<string>();
                string? nextToken = null;

                do
                {
                    var request = new ListNamedQueriesRequest
                    {
                        WorkGroup = workgroup,
                        NextToken = nextToken
                    };

                    var response = client.ListNamedQueriesAsync(request).GetAwaiter().GetResult();
                    ids.AddRange(response.NamedQueryIds);
                    nextToken = response.NextToken;
                }
                while (!string.IsNullOrEmpty(nextToken));

                return JsonConvert.SerializeObject(ids, Formatting.None);
            });
        }
    }
}
