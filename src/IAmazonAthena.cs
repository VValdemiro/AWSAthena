using OutSystems.ExternalLibraries.SDK;

namespace AWSAthena
{
    /// <summary>
    /// OutSystems External Library interface for AWS Athena.
    /// Exposes Athena query execution and result retrieval actions to ODC apps.
    /// </summary>
    [OSInterface(
        Name = "AWSAthena",
        Description = "Provides actions to run queries against Amazon Athena and retrieve results from S3.",
        IconResourceName = "AWSAthena.resources.icon.png")]
    public interface IAmazonAthena
    {
        /// <summary>
        /// Starts the execution of an Athena SQL query and returns the QueryExecutionId.
        /// </summary>
        [OSAction(
            Description = "Starts an Athena query execution and returns the QueryExecutionId.",
            ReturnName = "QueryExecutionId",
            ReturnDescription = "Unique identifier of the query execution.",
            ReturnType = OSDataType.Text)]
        string StartQueryExecution(
            [OSParameter(Description = "AWS region (e.g. us-east-1).", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "SQL query string to execute.", DataType = OSDataType.Text)]
            string QueryString,
            [OSParameter(Description = "Athena database to query.", DataType = OSDataType.Text)]
            string Database,
            [OSParameter(Description = "S3 output location (e.g. s3://my-bucket/results/).", DataType = OSDataType.Text)]
            string OutputLocation,
            [OSParameter(Description = "Optional workgroup name. Defaults to 'primary'.", DataType = OSDataType.Text)]
            string WorkGroup);

        /// <summary>
        /// Retrieves the current status of an Athena query execution.
        /// </summary>
        [OSAction(
            Description = "Returns the current state of an Athena query execution (QUEUED, RUNNING, SUCCEEDED, FAILED, CANCELLED).",
            ReturnName = "State",
            ReturnDescription = "Current state of the query execution.",
            ReturnType = OSDataType.Text)]
        string GetQueryExecutionStatus(
            [OSParameter(Description = "AWS region.", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "QueryExecutionId returned by StartQueryExecution.", DataType = OSDataType.Text)]
            string QueryExecutionId);

        /// <summary>
        /// Waits (polls) for a query to finish and returns its final state.
        /// TimeoutSeconds is clamped to 85 s (ODC action limit is 95 s; 10 s
        /// reserved for AWS latency). For long-running queries use the async
        /// pattern: StartQueryExecution, poll GetQueryExecutionStatus from
        /// ODC logic, then call GetQueryResults.
        /// </summary>
        [OSAction(
            Description = "Polls Athena until the query reaches a terminal state (SUCCEEDED, FAILED or CANCELLED). TimeoutSeconds is capped at 85 s to stay within the ODC 95-second action limit. Use 0 for the safe default of 80 s.",
            ReturnName = "FinalState",
            ReturnDescription = "Terminal state of the query execution.",
            ReturnType = OSDataType.Text)]
        string WaitForQueryCompletion(
            [OSParameter(Description = "AWS region.", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "QueryExecutionId to poll.", DataType = OSDataType.Text)]
            string QueryExecutionId,
            [OSParameter(Description = "Maximum seconds to wait (0 = default 80 s, max 85 s). Values above 85 are clamped.", DataType = OSDataType.Integer)]
            int TimeoutSeconds,
            [OSParameter(Description = "Polling interval in seconds. Default is 5.", DataType = OSDataType.Integer)]
            int PollIntervalSeconds);

        /// <summary>
        /// Retrieves query results as a JSON array (column-keyed objects).
        /// Only valid for queries in the SUCCEEDED state.
        /// JSON is capped at 5 MB (ODC hard limit is 5.5 MB).
        /// When the payload limit is exceeded, an error is thrown with the
        /// row count and NextToken availability — JSON is never silently truncated.
        /// Duplicate column names retain the last value.
        /// </summary>
        [OSAction(
            Description = "Returns all rows from a SUCCEEDED Athena query as a JSON array. Throws if the result exceeds the 5 MB ODC payload limit — use MaxRows to bound result size. Duplicate column names retain the last value.",
            ReturnName = "ResultJson",
            ReturnDescription = "JSON array where each element is an object mapping column names to values.",
            ReturnType = OSDataType.Text)]
        string GetQueryResults(
            [OSParameter(Description = "AWS region.", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "QueryExecutionId of a SUCCEEDED query.", DataType = OSDataType.Text)]
            string QueryExecutionId,
            [OSParameter(Description = "Maximum number of rows to return. 0 means all rows.", DataType = OSDataType.Integer)]
            int MaxRows);

        /// <summary>
        /// Convenience action: runs a query end-to-end and returns the results as JSON.
        /// TimeoutSeconds is capped at 85 s. For long-running queries use the
        /// async pattern instead.
        /// </summary>
        [OSAction(
            Description = "Executes an Athena query synchronously and returns results as a JSON array. TimeoutSeconds is capped at 85 s (ODC limit). Use MaxRows to control response size.",
            ReturnName = "ResultJson",
            ReturnDescription = "JSON array of result rows.",
            ReturnType = OSDataType.Text)]
        string ExecuteQuery(
            [OSParameter(Description = "AWS region.", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "SQL query string to execute.", DataType = OSDataType.Text)]
            string QueryString,
            [OSParameter(Description = "Athena database to query.", DataType = OSDataType.Text)]
            string Database,
            [OSParameter(Description = "S3 output location (e.g. s3://my-bucket/results/).", DataType = OSDataType.Text)]
            string OutputLocation,
            [OSParameter(Description = "Optional workgroup name. Defaults to 'primary'.", DataType = OSDataType.Text)]
            string WorkGroup,
            [OSParameter(Description = "Maximum seconds to wait for completion. Default is 300.", DataType = OSDataType.Integer)]
            int TimeoutSeconds,
            [OSParameter(Description = "Maximum number of rows to return. 0 means all rows.", DataType = OSDataType.Integer)]
            int MaxRows);

        /// <summary>
        /// Stops a running or queued Athena query.
        /// </summary>
        [OSAction(
            Description = "Requests cancellation of a running or queued Athena query.",
            ReturnName = "Success",
            ReturnDescription = "True if the stop request was accepted; False if the query was already in a terminal state.",
            ReturnType = OSDataType.Boolean)]
        bool StopQueryExecution(
            [OSParameter(Description = "AWS region.", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "QueryExecutionId to stop.", DataType = OSDataType.Text)]
            string QueryExecutionId);

        /// <summary>
        /// Lists named queries saved in Athena.
        /// </summary>
        [OSAction(
            Description = "Returns a JSON array of named query IDs available in the given workgroup.",
            ReturnName = "NamedQueryIdsJson",
            ReturnDescription = "JSON array of named query ID strings.",
            ReturnType = OSDataType.Text)]
        string ListNamedQueries(
            [OSParameter(Description = "AWS region.", DataType = OSDataType.Text)]
            string Region,
            [OSParameter(Description = "AWS Access Key ID.", DataType = OSDataType.Text)]
            string AccessKeyId,
            [OSParameter(Description = "AWS Secret Access Key.", DataType = OSDataType.Text)]
            string SecretAccessKey,
            [OSParameter(Description = "Workgroup to list named queries from. Defaults to 'primary'.", DataType = OSDataType.Text)]
            string WorkGroup);
    }
}
