# Course Waitlist (.NET)

Enrollment, drop, and FIFO waitlist promotion for **one** course offering. C# / .NET 10, with JSON-file persistence for candidate and offering state.

## Prerequisites
.NET 10 SDK (`dotnet --version` >= 10.0). Tests use xunit (restored from NuGet).

## Build, test, run
```bash
dotnet build
dotnet test                                   # regression suite
dotnet run --project src/CourseWaitlist.Demo  # interactive console
dotnet run --project src/CourseWaitlist.Api   # REST API + Swagger UI at http://localhost:5080/swagger
```

## Layout
- `src/CourseWaitlist/`: `CourseOffering`, `EnrollmentResult`, `EnrollmentStatus`, `OfferingSnapshot`
- `src/CourseWaitlist.Demo/`: interactive console demo
- `src/CourseWaitlist.Api/`: thin ASP.NET Core minimal API over the library (Swagger UI, `.http` sample requests)
- `tests/CourseWaitlist.Tests/`: xunit tests (capacity, duplicates, FIFO, prerequisites, invalid/repeated drops, concurrency)
- `docs/DESIGN.md`: design spec and assumptions
- `docs/AI_USE_RECORD.md`: AI prompt/use record and verification evidence

## Interactive demo
`dotnet run --project src/CourseWaitlist.Demo` opens a menu for enrollment, dropping, waitlist records, and CS101 status updates.
Course settings and the data-file location come from `appsettings.json` or environment variables. Candidate status, enrolled candidates,
and FIFO waitlist order are loaded from and saved to `data/course-waitlist.json`. The file is shared by the API and Demo by default;
stop the application before editing it manually. The default capacity is 10. Only candidates with CS101 status `Completed` are enrolled.
Candidates with `InProgress` or `NotStarted` status join the waitlist, even when a seat is open; they remain there until eligible.
Each open seat goes to the earliest eligible waitlisted candidate, skipping but retaining earlier ineligible candidates.

## REST API and Swagger
Set `CourseWaitlist.Api` as the startup project (or `dotnet run --project src/CourseWaitlist.Api`); the browser opens Swagger UI at
`http://localhost:5080/swagger`. Course name, capacity, certification course, and data-file path come from the `CourseWaitlist` section of `appsettings.json`.

| Method and path | Purpose | Responses |
|---|---|---|
| `POST /candidates/enroll` | Enroll or waitlist a candidate (body `{"candidateName":"Anaya","courseName":"AI Governance","cs101Status":"Completed"}`) | 201, 202, 409, 400 |
| `DELETE /candidates/{candidateName}/courses/{courseName}` | Drop or leave the waitlist | 200, 404, 400 |
| `PUT /candidates/{candidateName}/cs101-status` | Update status (body `{"status":"Completed"}`) | 200 |
| `GET /GetALLCandidateDetails` | Candidate records plus offering snapshot | 200 |
| `GET /GetAllWaitlistedCandidateDetails` | Waitlisted candidates in FIFO order with CS101 status and position | 200 |
| `GET /offering` | Enrolled list and waitlist (front first) | 200 |

To enroll, provide all three values: candidate name, the configured course name (`AI Governance`), and CS101 status (`Completed`, `InProgress`, or `NotStarted`). For example, POST `{"candidateName":"Anaya","courseName":"AI Governance","cs101Status":"InProgress"}` to `/candidates/enroll`. `Completed` candidates take an available seat or join the waitlist if full. `InProgress` and `NotStarted` candidates always join the waitlist; when a seat opens, the earliest eligible candidate is promoted while ineligible candidates retain their queue position. Any other course name is rejected. Retrieve candidate records and offering status with `GET /GetALLCandidateDetails`.

## Usage
```csharp
var done = new Dictionary<string, string[]> { ["ann"] = new[] { "CS101" } };
var course = new CourseOffering("CS201", capacity: 1, prerequisites: new[] { "CS101" },
                                completedCourses: id => done.GetValueOrDefault(id));
var r = course.Enroll("ann");   // EnrollmentStatus.Enrolled
```

## JSON persistence
`data/course-waitlist.json` contains candidate records and current enrolled/waitlist order. Enrollment, drop, and certification status operations save the updated data via a temporary file followed by an atomic replacement. The configured path is `CourseWaitlist:DataFilePath`; use the environment variable `CourseWaitlist__DataFilePath` to override it. The JSON file is loaded on startup, so manual edits should be made while both applications are stopped. Back it up before manual editing. Invalid JSON, unsupported schema versions, and course/capacity mismatches fail explicitly rather than silently resetting the data.

## Limitations and follow-up risks
- JSON file storage is intended for a local single-process demonstration. Do not run API and Demo concurrently against the same file; cross-process updates are not transactionally coordinated. For concurrent production use, replace `IWaitlistDataStore` with a database-backed implementation.
- Eligibility lookup runs under the lock; a slow remote lookup serializes requests.
- If the lookup throws during a drop, the exception propagates: the drop stays applied, the seat stays open, no waitlist entry is lost, and the next enroll/drop fills the seat first.
- Waitlist operations are O(n); fine for one offering.
- Skip-and-retain means a permanently ineligible waitlisted learner holds a queue slot until they drop; there is no expiry.
- No starter project was supplied. If one is provided, reconcile the model, persistence and locking pattern with it.
- The API has no automated endpoint tests (domain logic is covered by the library tests); it was verified by manual HTTP calls. The Swagger UI itself (Swashbuckle 10.3.1) was not run in the authoring sandbox.
- The learner-records endpoints are an in-memory test aid, not an identity integration.
- The xunit project was not executed in the authoring sandbox (NuGet blocked); see the AI-use record for how it was verified. Run `dotnet test` on your machine to confirm.
