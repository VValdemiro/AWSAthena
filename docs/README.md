# AWSAthena – OutSystems Developer Cloud External Library

An ODC External Library that exposes Amazon Athena query operations as first-class
OutSystems Server Actions.

---

## Contents

- [Overview](#overview)
- [Project Structure](#project-structure)
- [Prerequisites](#prerequisites)
- [Build & Package](#build--package)
- [Deployment to ODC Portal](#deployment-to-odc-portal)
  - [Uploading the icon](#uploading-the-icon)
- [Available Actions](#available-actions)
- [Configuration](#configuration)
- [Running Tests](#running-tests)
- [Troubleshooting](#troubleshooting)

---

## Overview

**AWSAthena** wraps the [AWS SDK for .NET – Amazon Athena](https://docs.aws.amazon.com/sdkfornet/v3/apidocs/items/Athena/NAthena.html)
and surfaces the following operations to ODC applications:

| ODC Action | Description |
|---|---|
| `StartQueryExecution` | Submits an Athena query and returns `QueryExecutionId` |
| `GetQueryExecutionStatus` | Returns the current state of a query |
| `WaitForQueryCompletion` | Polls until terminal state (SUCCEEDED / FAILED / CANCELLED) |
| `GetQueryResults` | Returns all rows as a JSON array |
| `ExecuteQuery` | Convenience wrapper: start → wait → results in one call |
| `StopQueryExecution` | Cancels a running or queued query |
| `ListNamedQueries` | Lists saved named query IDs in a workgroup |

---

## Project Structure

```
C:\Componente\AWSAthena\
├── AWSAthena.sln                   # Visual Studio solution
├── icon.png                        # Component icon (upload to ODC Portal)
├── src\
│   ├── AWSAthena.csproj            # Main project (net8.0)
│   ├── IAmazonAthena.cs            # OSInterface definition
│   └── AmazonAthena.cs             # Implementation class
├── AWSAthena.Tests\
│   ├── AWSAthena.Tests.csproj      # xUnit test project
│   └── AmazonAthenaTests.cs        # Unit + integration tests
├── deploy\
│   └── build-and-package.ps1       # Build and zip script
└── docs\
    └── README.md                   # This file
```

---

## Prerequisites

| Requirement | Version |
|---|---|
| .NET SDK | 8.0 or later |
| AWS account | with Athena and S3 permissions |
| ODC Organization | with External Libraries feature enabled |

---

## Build & Package

```powershell
# From the solution root
.\deploy\build-and-package.ps1
```

This script:
1. Restores NuGet packages.
2. Publishes the project in Release mode.
3. Copies `icon.png` into the publish staging folder.
4. Produces **`C:\Componente\AWSAthena\AWSAthena.zip`**.

---

## Deployment to ODC Portal

1. Open your ODC Portal and navigate to **External Libraries**.
2. Click **Upload** and select `AWSAthena.zip`.
3. ODC will introspect the assembly, detect the `[OSInterface]` attribute, and
   register all actions.
4. Publish the library to your environment(s).
5. In your ODC application, add a dependency on **AWSAthena** to consume the
   Server Actions.

### Uploading the icon

The `icon.png` file (located at the solution root) is the official component icon.

**How to associate it in the ODC Portal:**

1. After uploading `AWSAthena.zip`, open the External Library detail page.
2. Click the icon placeholder / **Change Icon** button.
3. Upload `icon.png` directly from `C:\Componente\AWSAthena\icon.png`.

**Supported icon requirements (ODC Portal):**
- Format: **PNG**
- Recommended size: **64 × 64 px** or **128 × 128 px**
- Maximum file size: **1 MB**
- Background: transparent or solid colour

> The icon is also embedded in the assembly as an embedded resource
> (`AWSAthena.icon.png`) and referenced in the `[OSInterface]` attribute via
> `IconResourceName`. This allows ODC to display it automatically if the portal
> picks it up from the assembly manifest.

---

## Available Actions

### StartQueryExecution

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region (e.g. `us-east-1`) |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| QueryString | Text | SQL query to execute |
| Database | Text | Athena database name |
| OutputLocation | Text | S3 URI for results (e.g. `s3://bucket/out/`) |
| WorkGroup | Text | Athena workgroup (default: `primary`) |

**Returns:** `QueryExecutionId` (Text)

---

### GetQueryExecutionStatus

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| QueryExecutionId | Text | ID returned by StartQueryExecution |

**Returns:** `State` – one of `QUEUED`, `RUNNING`, `SUCCEEDED`, `FAILED`, `CANCELLED`

---

### WaitForQueryCompletion

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| QueryExecutionId | Text | Query to poll |
| TimeoutSeconds | Integer | Max wait time (0 → 300 s) |
| PollIntervalSeconds | Integer | Polling frequency (0 → 5 s) |

**Returns:** `FinalState` (Text)  
**Throws:** `TimeoutException` if the query does not complete within `TimeoutSeconds`.

---

### GetQueryResults

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| QueryExecutionId | Text | SUCCEEDED query ID |
| MaxRows | Integer | Row limit (0 = all rows) |

**Returns:** `ResultJson` – JSON array of objects, e.g.:
```json
[{"col1":"val1","col2":"val2"},{"col1":"val3","col2":"val4"}]
```

---

### ExecuteQuery (convenience)

Combines `StartQueryExecution` + `WaitForQueryCompletion` + `GetQueryResults`.

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| QueryString | Text | SQL query |
| Database | Text | Athena database |
| OutputLocation | Text | S3 output URI |
| WorkGroup | Text | Workgroup (default: `primary`) |
| TimeoutSeconds | Integer | Max wait (0 → 300 s) |
| MaxRows | Integer | Row limit (0 = all) |

**Returns:** `ResultJson` (Text)

---

### StopQueryExecution

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| QueryExecutionId | Text | Query to cancel |

**Returns:** `Success` (Boolean) – `True` if the cancellation request was accepted.

---

### ListNamedQueries

| Parameter | Type | Description |
|---|---|---|
| Region | Text | AWS region |
| AccessKeyId | Text | AWS Access Key ID |
| SecretAccessKey | Text | AWS Secret Access Key |
| WorkGroup | Text | Workgroup (default: `primary`) |

**Returns:** `NamedQueryIdsJson` – JSON array of named query ID strings.

---

## Configuration

AWS credentials are passed per-action. For production use, consider storing them
in ODC **Secret Manager** (or an ODC **Configuration** item) and passing them
into the action parameters rather than hard-coding them.

Minimum IAM permissions required:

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

---

## Running Tests

```powershell
# Unit tests only (no AWS credentials needed)
dotnet test AWSAthena.Tests\AWSAthena.Tests.csproj --filter "Category!=Integration"

# All tests including integration (requires environment variables)
$env:ATHENA_REGION            = "us-east-1"
$env:ATHENA_ACCESS_KEY        = "AKID..."
$env:ATHENA_SECRET_KEY        = "SECRET..."
$env:ATHENA_DATABASE          = "default"
$env:ATHENA_OUTPUT_LOCATION   = "s3://my-bucket/results/"

dotnet test AWSAthena.Tests\AWSAthena.Tests.csproj
```

---

## Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| `InvalidClientTokenId` | Wrong Access Key ID | Verify `AccessKeyId` |
| `SignatureDoesNotMatch` | Wrong Secret Access Key | Verify `SecretAccessKey` |
| `Query FAILED` state | Bad SQL or missing Glue metadata | Check query syntax and Glue catalog |
| `AccessDeniedException` | Missing IAM permissions | Attach the policy shown above |
| `TimeoutException` from WaitForQueryCompletion | Query took too long | Increase `TimeoutSeconds` or optimise the query |
| ODC portal rejects the ZIP | Wrong .NET target or missing `[OSInterface]` | Ensure `net8.0` target and rebuild |

---

*AWSAthena External Library – OutSystems Developer Cloud*
