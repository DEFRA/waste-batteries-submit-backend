# waste-batteries-submit-backend

API for battery compliance scheme placed-on-market (POM) submissions, built on the core delivery C# ASP.NET backend template.

The target data model is the Compliance Scheme POM Submission page in the [waste-batteries-docs](https://github.com/DEFRA/waste-batteries-docs/blob/main/technology/data-architecture/compliance-scheme-pom-submission/README.md) repository. This page describes what this service implements.

* [Placed-on-market submissions](#placed-on-market-submissions)
* [Install MongoDB](#install-mongodb)
* [Inspect MongoDB](#inspect-mongodb)
* [Testing](#testing)
* [Running](#running)
* [Dependabot](#dependabot)


### Placed-on-market submission endpoints

All requests expect a Defra ID bearer token. `GET /pom-submissions` and `GET /pom-submissions/{id}` also accept the obligations service token, or an Entra access token with the `admin` role and `Submissions.Read`. `POST /pom-submissions/upsert-batch` also accepts an Entra access token with the `admin` role and `Submissions.Write`.

`POST /pom-submissions` creates one initial submission for one scheme, member, year and quarter. The response is `201 Created`, with `Location: /pom-submissions/{id}` and the stored submission as the body. Documents are stored in the `pom-submissions` collection. The submission and its outbox event commit or roll back in one transaction.

`PATCH /pom-submissions` amends the current submission, using the supplied scheme, member, year and quarter to find it. The amendment inserts a new version and sets the previous submission so it is no longer current. The response is `200 OK` and the new stored submission is the body. The new submission, the update of the previous submission, and the outbox event commit or roll back in one transaction.

`POST /pom-submissions/upsert-batch` creates or amends a batch of submissions. The body is a required JSON array, with each element has the same shape as a single create or amend. A submission is created when no current row exists for its scheme, member, year and quarter, and amended when one does. The response is `200 OK` and the body is a JSON array in the same order as the request is returned with the `requestIndex`, `id` (the submission just saved), `schemeOrgId`, `memberOrgId`, `compliancePeriodYear`, `compliancePeriodQuarter`, and `action` (`Created` or `Amended`). The submissions and the outbox events commit or roll back in one transaction.

`GET /pom-submissions/{id}` returns the stored submission as `200 OK`. Accepting gzip does not compress this response. The read is by id, so a submission that is no longer current is still returned.

`GET /pom-submissions` returns a page of submission objects. The filters are combined with AND: `schemeOrgId`, `memberOrgId`, `compliancePeriodYears` (array), `compliancePeriodQuarters` (array), and `returnCurrentOnly` (optional, defaults to true if omitted). When it is false, the list includes current submissions and submissions that are no longer current. At least one of `schemeOrgId`, `memberOrgId`, `compliancePeriodYears` or `compliancePeriodQuarters` is required. `returnCurrentOnly` alone does not satisfy that rule.
A missing `pageSize`, or one above the limit for that request, is replaced by `MaxPageSize` or `MaxGzipPageSize` (see below). A smaller `pageSize` is kept. `pageNumber` defaults to 1. A page past the end returns the last page. The JSON body has `items`, `pageNumber`, `pageSize`, `totalPages`, `totalCount`, `hasPreviousPage` and `hasNextPage`. No match is `200` with an empty `items` array. The list is gzip-compressed when the caller accepts gzip. A single submission is not. 

#### Page sizes when getting list of submissions

`PomSubmission:MaxPageSize` is the page size when the caller does not accept gzip. `PomSubmission:MaxGzipPageSize` is the page size when `Accept-Encoding` includes `gzip` or `*` with a quality above 0. `gzip;q=0` does not accept gzip, so the smaller limit applies and the body is plain JSON. A caller that does not accept gzip still receives `200` and uncompressed JSON. The response does not fail.

Both numbers were calculated for the current `PomSubmissionModel` shape, using the maximum likely array and field characters.  See `MeasuredPomSubmission.Distinct` for details of this. If that class changes, measure the plain JSON and the gzip response again and update both settings. Until that is done, the limits are for the old shape and a page can pass the 10 MiB CDP payload limit (10,485,760 bytes). The unit tests in `PomSubmissionPageBudgetTests` read `MaxPageSize` and `MaxGzipPageSize` and fail when either full page is not under 10 MiB.

#### Batch size when upserting submissions

When consumers of this API call the `upsert-batch` they will need to ensure that they do not pass the payload limit, otherwise the request will never reach this API.

As well as testing the page sizes for the get list response (see above) the unit tests in `PomSubmissionPageBudgetTests` also have the `RoundedBatchSize` - which is the number of requests the consumers can include in their `upsert-batch` request before hitting 10 MiB.  If the model shape subsequently changes, highlighting that we can allow more or less than submissions then this unit test will fail.  This will allow us to update the frontend limits for the upsert at the point the model shape changes.

Because returning the fully saved submission for each item in the batch would exceed the payload even quicker, upon a successful save we are returning the following for each item in the upsert to help identify what happened to which item:

The `requestIndex`, `id` (the submission just saved), `schemeOrgId`, `memberOrgId`, `compliancePeriodYear`, `compliancePeriodQuarter`, and `action` (`Created` or `Amended`). 

#### Request JSON

```json
{
  "schemeOrgId": "674a1b2c3d4e5f6789012345",
  "memberOrgId": "674a1b2c3d4e5f6789012346",
  "memberName": "Northwind Batteries Ltd",
  "memberBprn": "BPRN01193",
  "schemeMembershipRef": "SCH-00417",
  "compliancePeriodYear": 2026,
  "compliancePeriodQuarter": "Quarter 2",
  "dataBasis": "Actual",
  "tonnageEntries": [
    {
      "classification": {
        "chemistry": "Alkaline"
      },
      "tonnes": "12.500"
    }
  ]
}
```

`compliancePeriodQuarter` must be `Quarter 1`, `Quarter 2`, `Quarter 3` or `Quarter 4`. Create, amend and batch upsert reject any other value.

The service sets these on the stored submission and includes them in responses:

- `id`
- `schemaVersion` (constant 1; a stored-shape change is a code change)
- `version` (from `PomSubmission:InitialVersion`, default 1; an amendment stores one more than the submission it replaces)
- `status` (from `PomSubmission:InitialStatus`, default Submitted)
- `isCurrent` (true on a new or amended submission; the superseded submission is set to false)
- `submittedOnUtc` (set to `createdAtUtc` when the status text is Submitted)
- `createdAtUtc`
- `updatedAtUtc` (null on create; set on the superseded submission)
- `supersedesSubmissionId` (null on create; set on the amendment)

Each tonnage entry also stores:

- `id`
- `activity` (from `PomSubmission:InitialActivity`, default Placed)
- `batteryCategory` (from `PomSubmission:InitialBatteryCategory`, default Portable; not accepted on the request) 

Two unique indexes cover a submission. The current-row index is `schemeOrgId`, `memberOrgId`, `compliancePeriodYear` and `compliancePeriodQuarter`, partial on `isCurrent: true`, so one current submission can use that key. The version index is those fields plus `version`, so each version of that key is stored once, including submissions that are no longer current.

The other indexes are scheme plus year plus quarter, member plus year where `isCurrent` is true, `memberBprn`, chemistry plus battery category on the entries, and a sparse index on `supersedesSubmissionId`.

#### Outbox pattern when saving a submission

Each of the saves writes one outbox document per distinct scheme and compliance year, meaning several members or quarters for the same scheme and year share one event for a batch upsert.

This is done within the same transaction, which ensures that the save and the outbox are an atomic operation. A relay in this process then publishes each unsent document to the service's SNS topic. Consumers subscribe a queue to that topic.

The outbox event document is stored in the `outbox` collection with 
- `id` (a GUID, the same value if the transaction is retried), 
- `eventType` (`PomSubmissionCreated`, `PomSubmissionAmended`, or `PomSubmissionSaved` when one scheme and year both creates and amends),
- `schemaVersion` (set by the submission event, constant 1), 
- `subjectId` (the scheme id and year), 
- `version` (the commit time in unix milliseconds, so a later save orders after an earlier one), 
- `partitionKey` (the scheme id), 
- `occurredAtUtc`, 
- `actorId` (the users id from the configured JWT user-id claim, otherwise the name claim), 
- `correlationId` (from the `x-cdp-request-id` header, if passed in, else the activity trace id if this exists, else a new id), 
- `sent`, 
- `schemeOrgId`,
- `compliancePeriodYear`. 
 
`sent` is false when the document is written. `sentAtUtc` and `expiresAtUtc` are omitted until the relay publishes the event. `expiresAtUtc` is `sentAtUtc` plus `OutboxRelayDefault:RetentionDays` (90 by default). `claimedBy` and `claimedUntilUtc` are omitted until a relay claims the document, and are removed when that publish succeeds or fails. `attemptCount` is omitted while it is zero. A failed publish sets `attemptCount` and `nextAttemptAtUtc`. Both are removed once the event is sent. `nextAttemptAtUtc` is omitted until a publish fails.

An index named `sent_event_type_occurred_at` is on `sent`, then `eventType`, then `occurredAtUtc`. A unique index named `subject_version` is on `subjectId` then `version`, so one subject cannot store the same version twice.

A TTL index named `expires_at` deletes a document at `expiresAtUtc` (`expireAfterSeconds` 0). An unsent document has no `expiresAtUtc`, so it is not deleted.

The relay is a background service in this API. On each pass it claims up to `OutboxRelayDefault:BatchSize` (20 by default) of the oldest unsent documents whose `eventType` is one of its own, whose claim is missing or has expired, and whose next attempt is missing or due. It publishes each one and sets `sent`, `sentAtUtc` and `expiresAtUtc`. A claimed document stores `claimedBy` and `claimedUntilUtc`. A second instance cannot take that document until `claimedUntilUtc`. The publish call is cancelled after 30 seconds, which is shorter than `OutboxRelayDefault:LeaseSeconds` (60 by default), so a slow call fails and the claim is released before another task can publish the same document. A failed publish leaves `sent` false, clears `claimedBy` and `claimedUntilUtc`, and sets `attemptCount` and `nextAttemptAtUtc`, so the same document is tried again after a delay. The delay starts at `OutboxRelayDefault:RetryInitialDelaySeconds` (1) and is multiplied by `OutboxRelayDefault:RetryMultiplier` (2) after each failure, up to `OutboxRelayDefault:RetryMaxDelaySeconds` (300). The published `eventId` is the stored id. AWS assigns its own SNS message id on every publish, and the relay does not use that id.

The message body is `eventId`, `eventType`, `schemaVersion`, `subjectId`, `version` (the commit time in unix milliseconds, not the submission row's version), `partitionKey`, `occurredAt`, `actorId`, `correlationId`, `schemeOrgId` and `compliancePeriodYear`. `eventId` and `eventType` are the SNS message attributes. The message omits `sent`, `sentAtUtc`, `expiresAtUtc`, `claimedBy`, `claimedUntilUtc`, `attemptCount` and `nextAttemptAtUtc`.

`OutboxRelayDefault` holds the timings shared by every relay. `PomSubmissionOutboxRelay` is the POM submission relay: `Enabled`, `TopicArn` and `ServiceUrl`. A value set there replaces the matching `OutboxRelayDefault` value for that relay only.

The contract for the three event types, with a schema and an example of each, is [contracts/pom-submission-events/pom-submission-events.json](contracts/pom-submission-events/pom-submission-events.json). It is an AsyncAPI 3.0 document. The unit tests check that file against the JSON the relay publishes.

The POM relay publishes `PomSubmissionOutboxEvent.AllEventTypes`. Those are the same constants the save writes (`PomSubmissionCreated`, `PomSubmissionAmended` and `PomSubmissionSaved`). The API does not start when that relay is on and `PomSubmissionOutboxRelay:TopicArn` is not an SNS topic ARN, or when the lease is not longer than the 30 second publish timeout. `OutboxRelayDefault:PollIntervalSeconds` defaults to 5.

In CDP the SNS has been setup by following the [cdp-documentation](https://github.com/DEFRA/cdp-documentation/blob/main/how-to/sqs-sns.md), with a standard SNS topic named `waste_batteries_submit_pom_submission_events`. `cdp-app-config` sets `PomSubmissionOutboxRelay__TopicArn` to that topic's ARN for dev, test, perf-test, ext-test and prod. Set `PomSubmissionOutboxRelay__Enabled` to false to leave events in the outbox.

Locally the relay publishes to the topic `waste_batteries_submit_pom_submission_events`. The queue `waste_batteries_obligations_pom_submission_evts_queue` is subscribed to that topic. These are the same names as the CDP topic and the obligations queue. After a successful publish the outbox document has `sent` true, `sentAtUtc` set and `expiresAtUtc` 90 days later. The claim and retry fields are removed. The document stays in Mongo. The envelope stays on that queue until something deletes it. [Running](#running) covers starting the API and reading that queue. 


### Docker Compose

A Docker Compose template is in [compose.yml](compose.yml).

A local environment with:

- Localstack for AWS services (S3, SQS)
- Redis
- MongoDB
- This service.
- A commented out frontend example.

```bash
docker compose up --build -d
```

A more extensive setup is available in [github.com/DEFRA/cdp-local-environment](https://github.com/DEFRA/cdp-local-environment)

### MongoDB

#### MongoDB via Docker

See above.

```
docker compose up -d --wait mongodb
```

The container starts a single-node replica set named `rs0`. The healthcheck initiates it and waits until the node is primary. `docker compose up` without `--wait` can return before that, and a save sent in that window fails.

#### MongoDB locally

Alternatively install MongoDB locally. Creates, amendments and batch upserts use a multi-document transaction, so the local server has to be a single-node replica set. A standalone `mongod` rejects the transaction.

- Install [MongoDB](https://www.mongodb.com/docs/manual/tutorial/#installation) on your local machine
- Start MongoDB:

```bash
sudo mongod --replSet rs0 --bind_ip_all --dbpath ~/mongodb-cdp
```

- Initiate the set once. An existing standalone data directory can be initiated the same way:

```javascript
rs.initiate({_id: "rs0", members: [{_id: 0, host: "localhost:27017"}]})
```

Connect with `directConnection=true`. The development and Compose connection strings do. That keeps the driver on the server you named. A client that discovers the set would follow the member host, which inside Compose is not the host published to your machine.

#### Retries

Retryable reads and retryable writes stay at the MongoDB .NET driver default, which is on. The connection strings in this repo do not turn them off. A transient network error on a single-document read or write is retried by the driver. A create, an amendment and a batch upsert each run in one transaction with their outbox events. The driver retries that transaction when the error is labeled `TransientTransactionError`, and when the commit result is labeled `UnknownTransactionCommitResult`. Submission ids, outbox event ids and the timestamp are chosen before the transaction starts, so a retry writes the same documents. Duplicate-key conflicts and validation failures are not retried. The transaction aborts and nothing from that save is left behind.

#### MongoDB in CDP environments

In CDP environments a MongoDB instance is already set up
and the credentials exposed as environment variables.
That instance is a replica set, which is what the save transaction requires. The deployed connection string is supplied by the platform. Do not add `directConnection=true` there: the driver should discover the set.


### Inspect MongoDB

To inspect the Database and Collections locally:
```bash
mongosh "mongodb://127.0.0.1:27017/?directConnection=true"
```

You can use the CDP Terminal to access the environments' MongoDB.

### Testing

```bash
dotnet test
```

`dotnet test` runs both suites. The pull request check and the SonarCloud check both use it. The pull request check fails when line coverage of `WasteBatteriesSubmitBackend` is below 90%.

`WasteBatteriesSubmitBackend.Tests.Common` holds the shared clock, capturing logger, and sample submissions used by both suites.

`WasteBatteriesSubmitBackend.Tests.Unit` covers validators, mapping, the submission service and handlers without hosting the API.

`WasteBatteriesSubmitBackend.Tests.Integration` hosts the API in process with `WebApplicationFactory`. The placed-on-market submission tests start MongoDB 7 as a single-node replica set with Testcontainers, so Docker must be running. The replica set is what lets a save commit or roll back the submission writes and the outbox events together.

### Running

When the Batteries services run together locally, each one uses these ports. `dotnet run` binds this API to port 8086.

| Service      | UI   | API  |
| ------------ | ---- | ---- |
| Registration | 3000 | 8085 |
| Submissions  | 3001 | 8086 |
| Obligations  | 3002 | 8087 |
| Admin panel  | 3003 | n/a  |

The Development launch profile listens on <http://localhost:8086>. Swagger UI is at `/swagger`. In that profile the relay is on. It publishes to floci at `http://localhost:4566` about every 5 seconds (`OutboxRelayDefault:PollIntervalSeconds`).

#### API from the debugger or the command line

Start MongoDB and floci from this repo. When the floci container starts, `compose/floci/start.d/10-setup-resources.sh` creates the topic `waste_batteries_submit_pom_submission_events` and the queue `waste_batteries_obligations_pom_submission_evts_queue`.

```bash
docker compose up -d --wait mongodb floci
dotnet run --project src/WasteBatteriesSubmitBackend --launch-profile Development
```

Visual Studio uses the same Development profile. The profile sets the local floci credentials (`AWS_ACCESS_KEY_ID` and `AWS_SECRET_ACCESS_KEY` are `test`).

To run the submit UI against this API, start the Defra ID stub, MongoDB and floci from `waste-batteries-submit-frontend`, then the UI. That compose publishes port 4566, so leave floci stopped in this repo while you do.

```bash
docker compose up -d cdp-defra-id-stub mongodb
npm install
npm run dev
```

The frontend floci script `compose/floci/start.d/30-create-submit-outbox-topic.sh` creates the same topic and queue. Then run this API with the Development profile, as above. Create or amend a submission. Within about one poll the matching outbox document is `sent` and the envelope is on the queue.

#### API in Compose

```bash
docker compose up --build -d
```

The API container listens on <http://localhost:8085>. The relay in that container publishes to `http://floci:4566`.

#### Read a published message

The queue is `waste_batteries_obligations_pom_submission_evts_queue`. These commands run the AWS CLI that is already in the floci image, so they work on Windows, macOS and Linux with Docker alone. Run them from the directory of the Compose file that started floci: this repo, or `waste-batteries-submit-frontend` when the UI compose started it.

Count the messages waiting:

```bash
docker compose exec floci aws sqs get-queue-attributes --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue --attribute-names ApproximateNumberOfMessages
```

Read one envelope and leave it visible on the queue:

```bash
docker compose exec floci aws --no-cli-pager sqs receive-message --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue --visibility-timeout 0 --message-attribute-names All
```

A receive returns one message. That is the SQS default for `--max-number-of-messages`. A batch upsert publishes one event per distinct scheme and compliance year, so a batch that covers more than one scheme or year leaves several envelopes on the queue. `--visibility-timeout 0` puts that message straight back, and the next call often receives it again.

`eventType` in the body is `PomSubmissionCreated`, `PomSubmissionAmended`, or `PomSubmissionSaved`. The same value is the `eventType` message attribute. `--message-attribute-names All` includes that attribute. Without it the response shows the body only.

Read up to 10 envelopes in one call, which is the SQS maximum per receive:

```bash
docker compose exec floci aws --no-cli-pager sqs receive-message --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue --visibility-timeout 0 --max-number-of-messages 10 --message-attribute-names All
```

`--no-cli-pager` prints the whole response in the terminal. Without it the AWS CLI opens a pager once the JSON is longer than the window. The pager waits at the bottom of the first screen, and its status line reads `standard input`. Events further down the response look missing until you press Space to scroll, or `q` to leave the pager.

`--visibility-timeout 0` keeps every returned message visible to the next read. A receive without it hides those messages for the queue's visibility timeout. Messages stay on the queue until something deletes them. When more than 10 are waiting, leave the visibility timeout off for the first call so those 10 stay hidden, then call again for the rest. With the timeout left at 0, the next call can return the same messages.

Clear every message from the local queue. This leaves the queue and its SNS subscription in place:

```bash
docker compose exec floci aws --no-cli-pager sqs purge-queue --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue
```

SQS accepts one purge every 60 seconds. A second call inside that window fails. The command returns no body when the purge is accepted.

With the [AWS CLI](https://docs.aws.amazon.com/cli/latest/userguide/getting-started-install.html) installed on the machine, call floci on localhost directly:

```bash
aws --no-cli-pager --endpoint-url http://localhost:4566 sqs get-queue-attributes --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue --attribute-names ApproximateNumberOfMessages
```

```bash
aws --no-cli-pager --endpoint-url http://localhost:4566 sqs receive-message --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue --visibility-timeout 0 --max-number-of-messages 10 --message-attribute-names All
```

```bash
aws --no-cli-pager --endpoint-url http://localhost:4566 sqs purge-queue --queue-url http://localhost:4566/000000000000/waste_batteries_obligations_pom_submission_evts_queue
```

#### Authorization

The backend requires a bearer token in the `Authorization` header for every endpoint
except `/health`, `/openapi/v1.json`, and `/swagger`. A user sends a Defra ID access
token. `GET /pom-submissions` and `GET /pom-submissions/{id}` also accept a service
token for `waste-batteries-obligations-be`. On CDP the service token is an AWS STS web identity token whose
audience is `waste-batteries-submit-backend`. The platform sets `CDP_JWT_ISSUER`,
`CDP_JWT_OIDC_URL` and `CDP_JWT_JWKS_URI`. The signing-key request uses the CDP proxy.

`GET /pom-submissions` and `GET /pom-submissions/{id}` also accept an Entra access
token. The caller must have the `admin` app role and `scp` of `Submissions.Read`.
`POST /pom-submissions/upsert-batch` also accepts an Entra access token. The caller
must have the `admin` app role and `scp` of `Submissions.Write`. An ID token has no
`scp` and is refused.

Entra is optional locally. On CDP set `Entra__MetadataAddress`, `Entra__Audience`, and `Entra__RequiredRole`. `Entra__Audience` is the Application ID URI, `api://<client-id>`. The API also accepts the client id, `api://<client-id>/Submissions.Read`, and `api://<client-id>/Submissions.Write`. Leave `Entra__MetadataAddress` unset and the Entra handler is not registered.

Locally, `appsettings.Development.json` points Entra at the stub `http://localhost:3210/entra` with audience `default`. To check a real defradev access token, add `appsettings.Development.local.json` beside that file. The Development launch profile loads it when the file exists. It is gitignored, and only the `Entra` section is required. Those values replace the stub:

```json
{
  "Entra": {
    "MetadataAddress": "https://login.microsoftonline.com/6f504113-6b64-43f2-ade9-242e05780007/v2.0/.well-known/openid-configuration",
    "Audience": "4fe546c9-6e83-4503-8c5a-3ac7477afd88",
    "RequireHttpsMetadata": true,
    "RequiredRole": "admin"
  }
}
```

`Audience` in that file is the defradev client id. `api://4fe546c9-6e83-4503-8c5a-3ac7477afd88` works as well. Restart the API after adding the file. When `HTTP_PROXY` is set, the request for Entra signing keys uses that proxy.

Outside Production, Swagger UI is available at `/swagger` and the OpenAPI
document is available at `/openapi/v1.json`. Set `Swagger:Enabled` to `true`
to turn the explorer on in Production.

Local development uses the Defra ID stub values in `appsettings.Development.json`.
`ServiceAuth:Mode` is `Development` there, and `ServiceAuth:DevToken` is the shared
local token. Deployed environments must provide `Jwt__MetadataAddress` and
`Jwt__Audience` for the real Defra ID audience. Leave `ServiceAuth:Mode` as `Aws`.

### SonarCloud

SonarCloud analysis runs from the pull request, publish and publish-hotfix GitHub Action workflows.

To run the same scan locally:

```bash
SONAR_TOKEN=your-token ./sonarCloudLocal.sh
```

The script writes unresolved issues to `sonar-issues.json` and, when `python3`
is available, a copy/paste friendly `sonar-issues.md`.

To match the SonarCloud pull request summary view, pass the pull request key:

```bash
SONAR_TOKEN=your-token SONAR_PULL_REQUEST=1 ./sonarCloudLocal.sh
```

### Security scanning (ZAP)

Every pull request runs a **passive** [OWASP ZAP](https://www.zaproxy.org/)
scan as a `zap` job. The compose API is started from
[compose-github.override-zap.yml](./compose-github.override-zap.yml) and
`/health` is requested through the ZAP proxy so the daemon inspects the
response. There is no Playwright suite in this repo.

The pull request fails if ZAP reports any **High** alerts against this API
(port 8085). The assert script waits until ZAP's passive scan queue is empty
before it reads those alerts. Medium and Low findings stay in the report;
they do not fail the check. An empty scan (ZAP recorded no traffic on 8085)
also fails.

The HTML and JSON reports are uploaded as the `zap-test-report` artefact and
linked from a comment on the pull request.

ZAP is CI/test-only — it does not change app configuration.

To run the same scan locally:

```bash
docker compose -f compose.yml -f compose-github.override-zap.yml \
  up -d --wait floci mongodb your-backend
docker compose -f compose.yml -f compose-github.override-zap.yml up -d zap
# wait until http://127.0.0.1:8080 and http://localhost:8085/health answer
curl -fsS -x http://127.0.0.1:8080 http://localhost:8085/health
bash scripts/zap-assert.sh
docker compose -f compose.yml -f compose-github.override-zap.yml down
```

On PowerShell, `curl` is an alias for `Invoke-WebRequest` and does not accept
`-x`. After the same `docker compose` commands above, use `curl.exe` for the
proxied health check and `scripts/zap-assert.ps1` in place of the bash script.
Always `down` the overlay stack afterwards, including when the scan fails.

```powershell
curl.exe -fsS -x http://127.0.0.1:8080 http://localhost:8085/health
.\scripts\zap-assert.ps1
docker compose -f compose.yml -f compose-github.override-zap.yml down
```

### Dependabot

We have added an example dependabot configuration file to the repository. You can enable it by renaming
the [.github/example.dependabot.yml](.github/example.dependabot.yml) to `.github/dependabot.yml`


### About the licence

The Open Government Licence (OGL) was developed by the Controller of Her Majesty's Stationery Office (HMSO) to enable
information providers in the public sector to license the use and re-use of their information under a common open
licence.

It is designed to encourage use and re-use of information freely and flexibly, with only a few conditions.
