# AWSAthena

An **OutSystems Developer Cloud (ODC) External Library** that exposes Amazon Athena
query operations as native ODC Server Actions.

Built with **.NET 10** and the OutSystems External Libraries SDK 1.7.0.

---

## Table of Contents

- [Overview](#overview)
- [Features](#features)
- [Exposed ODC Actions](#exposed-odc-actions)
- [Requirements](#requirements)
- [Installation](#installation)
- [AWS Credential Configuration](#aws-credential-configuration)
- [Required IAM Permissions](#required-iam-permissions)
- [Usage Examples](#usage-examples)
- [Pagination](#pagination)
- [Timeout Limitations](#timeout-limitations)
- [Build and Test](#build-and-test)
- [Generating the ODC ZIP Package](#generating-the-odc-zip-package)
- [Known Limitations](#known-limitations)
- [Contributing](#contributing)
- [License](#license)

---

## Overview

AWSAthena lets ODC applications run SQL queries against Amazon Athena directly
from Server Actions, without leaving the OutSystems platform. Results are
returned as a JSON array that can be deserialized and used in ODC logic.

The library handles:

- Starting and monitoring query executions
- Polling until a query reaches a terminal state
- Paginating through Athena result pages
- Enforcing ODC payload and timeout limits before they cause runtime failures
- Wrapping AWS errors in clean exceptions that do not leak credentials

---

## Features

- **Seven ready-to-use ODC actions** covering the full Athena query lifecycle
- **Automatic pagination** — `GetQueryResults` fetches all pages via `NextToken`
- **ODC timeout protection** — `WaitForQueryCompletion` and `ExecuteQuery` cap
  `TimeoutSeconds` at **85 seconds** (ODC hard limit is 95 s; 10 s reserved for
  AWS latency and serialization overhead)
- **ODC payload protection** — `GetQueryResults` aborts with a descriptive error
  before the JSON response exceeds the **5 MB ODC payload limit** (hard limit 5.5 MB)
- **Safe error boundaries** — AWS exceptions are wrapped; stack traces and
  credential values never appear in error messages
- **Input validation** on every action — empty credentials, regions, query IDs,
  and query strings are rejected with clear `ArgumentException` messages before
  any AWS call is made
- **Embedded icon** — the component icon is embedded in the assembly and
  referenced via `IconResourceName` for automatic discovery by the ODC portal

---

## Exposed ODC Actions

| Action | Description |
|---|---|
| `StartQueryExecution` | Submits an SQL query to Athena and returns `QueryExecutionId` |
| `GetQueryExecutionStatus` | Returns the current state: `QUEUED`, `RUNNING`, `SUCCEEDED`, `FAILED`, `CANCELLED` |
| `WaitForQueryCompletion` | Polls until a terminal state is reached (capped at 85 s) |
| `GetQueryResults` | Returns all rows of a `SUCCEEDED` query as a JSON array (capped at 5 MB) |
| `ExecuteQuery` | Convenience wrapper: start + wait + results in a single call (capped at 85 s) |
| `StopQueryExecution` | Requests cancellation of a running or queued query |
| `ListNamedQueries` | Returns a JSON array of named query IDs in a workgroup |

---

## Requirements

| Requirement | Version |
|---|---|
| OutSystems Developer Cloud | Any current ODC organization |
| OutSystems External Libraries SDK | 1.7.0 (resolved automatically) |
| .NET SDK | **10.0** or later |
| AWS account | With Athena and S3 access |

> **.NET 8 is not supported.** ODC deprecated .NET 8 external libraries
> (error `OS-ELG-50024`). This library targets `net10.0` only.

---

## Installation

### From GitHub Releases (recommended)

1. Download `AWSAthena.zip` from the [Releases](../../releases) page.
2. In the ODC Portal, navigate to **External Libraries**.
3. Click **Upload** and select `AWSAthena.zip`.
4. After the library is processed, open the detail page and upload the icon
   (`resources/icon.png`) via **Change Icon**.
5. Publish the library to your environment(s).
6. In your ODC application, add a dependency on **AWSAthena** to consume the
   Server Actions.

### Build from source

See [Generating the ODC ZIP Package](#generating-the-odc-zip-package).

---

## AWS Credential Configuration

Credentials are passed as parameters to each action — no configuration files
or environment variables are required by the library itself.

| Parameter | Description |
|---|---|
| `Region` | AWS region, e.g. `us-east-1` |
| `AccessKeyId` | AWS Access Key ID |
| `SecretAccessKey` | AWS Secret Access Key |

**Security recommendation:** Store credentials in ODC **Secret Manager** or
**Configuration** items rather than hard-coding them in application logic.
Never store credentials in source code, ODC constants, or public repositories.

---

## Required IAM Permissions

The IAM user or role associated with the credentials must have at minimum:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": [
        "athena:StartQueryExecution",
        "athena:GetQueryExecution",
        "athena:GetQueryResults",
        "athena:StopQueryExecution",
        "athena:ListNamedQueries"
      ],
      "Resource": "*"
    },
    {
      "Effect": "Allow",
      "Action": [
        "s3:PutObject",
        "s3:GetObject",
        "s3:ListBucket"
      ],
      "Resource": [
        "arn:aws:s3:::YOUR-RESULTS-BUCKET",
        "arn:aws:s3:::YOUR-RESULTS-BUCKET/*"
      ]
    },
    {
      "Effect": "Allow",
      "Action": [
        "glue:GetDatabase",
        "glue:GetTable",
        "glue:GetPartitions"
      ],
      "Resource": "*"
    }
  ]
}
```

Replace `YOUR-RESULTS-BUCKET` with the name of your Athena results S3 bucket.

---

## Usage Examples

### Run a query and get results in one call

```
// In an ODC Server Action:
ResultJson = AWSAthena\ExecuteQuery(
    Region          = "us-east-1",
    AccessKeyId     = Application.AthenaKeyId,
    SecretAccessKey = Application.AthenaSecret,
    QueryString     = "SELECT id, name FROM my_database.my_table LIMIT 100",
    Database        = "my_database",
    OutputLocation  = "s3://my-results-bucket/athena-output/",
    WorkGroup       = "primary",
    TimeoutSeconds  = 60,
    MaxRows         = 100
)
// ResultJson is a JSON array: [{"id":"1","name":"Alice"},...]
```

### Async pattern for long-running queries

For queries expected to run longer than 85 seconds, use the async pattern
to stay within the ODC action execution limit:

```
// Step 1 — submit the query
QueryExecutionId = AWSAthena\StartQueryExecution(
    Region, AccessKeyId, SecretAccessKey,
    QueryString, Database, OutputLocation, WorkGroup
)

// Step 2 — poll status in an ODC loop (Timer or recursive logic)
State = AWSAthena\GetQueryExecutionStatus(
    Region, AccessKeyId, SecretAccessKey, QueryExecutionId
)
// Loop while State = "QUEUED" or State = "RUNNING"

// Step 3 — fetch results once SUCCEEDED
ResultJson = AWSAthena\GetQueryResults(
    Region, AccessKeyId, SecretAccessKey, QueryExecutionId,
    MaxRows = 0
)
```

### Stop a running query

```
Success = AWSAthena\StopQueryExecution(
    Region, AccessKeyId, SecretAccessKey, QueryExecutionId
)
// Returns True if cancelled, False if already in a terminal state
```

### List named queries in a workgroup

```
IdsJson = AWSAthena\ListNamedQueries(
    Region, AccessKeyId, SecretAccessKey, WorkGroup = "primary"
)
// IdsJson = ["id-aaa","id-bbb",...]
```

---

## Pagination

`GetQueryResults` and `ListNamedQueries` automatically paginate through all
result pages via `NextToken`. You do not need to handle pagination manually.

**Row limit:** Use the `MaxRows` parameter in `GetQueryResults` to bound the
number of rows returned. Set to `0` for all rows (subject to the payload limit).

**Payload limit:** `GetQueryResults` aborts with `InvalidOperationException` if
the accumulated JSON exceeds **5 MB**, returning the row count reached and
whether more pages were available. Use `MaxRows` to avoid this.

---

## Timeout Limitations

ODC enforces a **95-second hard execution limit** per Server Action call.

| Setting | Value |
|---|---|
| `TimeoutSeconds = 0` (default) | 80 seconds |
| Maximum accepted value | 85 seconds |
| Values above 85 | Automatically clamped to 85 |

For queries that run longer than 85 seconds, use the
[async pattern](#async-pattern-for-long-running-queries) described above.

---

## Build and Test

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Access to `nuget.org` for package restore

### Build

```powershell
dotnet build AWSAthena.sln --configuration Release
```

### Unit tests (no AWS credentials required)

```powershell
dotnet test AWSAthena.Tests\AWSAthena.Tests.csproj --filter "Category!=Integration"
```

Expected: **60 tests, 0 failures**.

### Integration tests (requires real AWS credentials)

```powershell
$env:ATHENA_REGION            = "us-east-1"
$env:ATHENA_ACCESS_KEY        = "AKID..."
$env:ATHENA_SECRET_KEY        = "SECRET..."
$env:ATHENA_DATABASE          = "default"
$env:ATHENA_OUTPUT_LOCATION   = "s3://my-bucket/results/"

dotnet test AWSAthena.Tests\AWSAthena.Tests.csproj
```

---

## Generating the ODC ZIP Package

```powershell
.\deploy\build-and-package.ps1
```

This script:

1. Restores NuGet packages
2. Publishes the library targeting `net10.0` in Release mode
3. Removes `.xml` and `.pdb` files from the staging folder
4. Copies `resources/icon.png` into the staging folder
5. Produces **`AWSAthena.zip`** at the solution root

Upload `AWSAthena.zip` to the ODC Portal under **External Libraries**.

---

## Known Limitations

- **Credentials passed per-call:** There is no connection pooling or cached
  credential store. Use ODC Secret Manager to avoid passing credentials in
  plain text through action parameters.
- **ODC 95-second action limit:** Queries running longer than 85 seconds must
  use the async pattern. The `ExecuteQuery` convenience action is not suitable
  for long-running analytical workloads.
- **5 MB JSON payload cap:** Very wide or large result sets must be bounded
  with `MaxRows`. Consider using Athena's CTAS (Create Table As Select) or
  UNLOAD feature to write large results directly to S3.
- **Duplicate column names:** When a query returns two columns with the same
  name, `GetQueryResults` retains the last value for that key in each row.
- **No streaming:** Results are fully buffered in memory before being returned.
  This is a constraint of the ODC External Library model.
- **No IAM role assumption:** Only static `AccessKeyId` / `SecretAccessKey`
  credentials are supported. IAM role chaining is not implemented.

---

## Contributing

Contributions are welcome. Please open an issue before submitting a pull
request for significant changes.

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/my-change`)
3. Make your changes with tests
4. Run `dotnet test --filter "Category!=Integration"` and confirm all pass
5. Submit a pull request

---

## License

[MIT](LICENSE)
