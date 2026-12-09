# AI Prompt and Use Record (.NET)

> **Candor note.** Drafted from the AI-assisted session that produced the code. Before submitting, check it against
> what you actually did, fill in the "Your decision" column, and correct anything that doesn't match your own review.
> No secrets or personal data were used in prompts.

**Tool:** Claude (chat). **Starter project:** none supplied; used the brief's fallback.

## Prompts
1. The assessment brief was provided as a document; AI was asked to complete it. It produced a Python in-memory prototype.
2. Prompt: *"build in .netCore"*. AI ported the design to C# / .NET 8 (later retargeted to .NET 10 after a runtime error on the developer machine), keeping the same policy and test intent.

3. Prompt: *"can we create API endpoints ... so that we can check in Swagger"*. AI added `CourseWaitlist.Api`.

## Suggestions and status
| Suggestion | AI's status | Your decision (accept/edit/reject) |
|---|---|---|
| Single `CourseOffering` class with result statuses instead of exceptions | proposed | |
| Ineligible at request time -> waitlist; skip and retain until eligible | implemented | |
| Ineligible at queue front -> skip and **retain** position | proposed | |
| `Enroll` runs `FillSeats()` before admitting a newcomer | proposed | |
| Drop of a waitlisted learner = withdrawal (small extension) | proposed | |
| Single `lock` around all operations (lookup included) | proposed | |
| Injected `completedCourses` lookup instead of a learner table | proposed | |
| Thin minimal API over the library; status -> HTTP code mapping (201/202/409/422/400/200/404) | proposed | |
| Learner-record PUT/GET endpoints as an in-memory test aid so eligibility can be driven from Swagger | proposed | |
| Swashbuckle.AspNetCore 10.3.1 for Swagger UI (version chosen from a web lookup) | proposed | |
| Target net8.0 (LTS); later retargeted to net10.0 because the developer machine had no .NET 8 runtime | proposed, edited | |

## Issues found during review
- Python version: first concurrency tests did not fail when the lock was removed (GIL hides the race). Added a
  slow-eligibility-lookup test; the C# version carries the same test from the start.
- The sandbox had no .NET SDK or NuGet access. Installed the SDK from apt; `dotnet restore` of the xunit project fails
  there, so **the xunit test project itself was never executed by the AI**.
- Workaround: the real test file `CourseOfferingTests.cs` was compiled unchanged against a throwaway stand-in for xunit's
  `[Fact]`/`Assert` (outside the repo) and run. This verifies the test logic and service, but not xunit wiring or
  `dotnet test` discovery. **Run `dotnet test` yourself and record the output here.**
- Eligibility-lookup-throws behavior: the drop stays applied and the seat stays open; documented and tested, but it is a
  design choice you should confirm.

- API bug found by testing: `GET /offering` returned `prerequisites: [CS101, CS101]` because configuration binding appends to a non-empty default array. Fixed (empty default + Distinct) and re-checked.
- Swagger UI/Swashbuckle could not be restored in the sandbox; the API was verified without it (Swagger lines stripped in a throwaway net8 copy). **Open Swagger on your machine and confirm.**

## Verification evidence
- `dotnet build` of `src/CourseWaitlist` with warnings-as-errors: 0 warnings, 0 errors. Demo project runs and prints the expected sequence.
- 20 tests passed in 3 consecutive runs via the stand-in runner.
- **Mutation checks** (temporarily broke `CourseOffering.cs`, confirmed failure, restored; final source identical to original):

| Mutation | Result |
|---|---|
| Promote last eligible instead of first | 4 fail |
| Skip eligibility check at promotion | 3 fail |
| Remove skipped learners instead of retaining | 3 fail |
| Remove pre-enroll `FillSeats()` | 2 fail |
| `<=` instead of `<` for capacity | 12 fail |
| Unknown/repeated drop mutates state | 2 fail |
| Lock removed (`lock (new object())`) | 1 fails (only the slow-lookup test detects it) |

- Your own verification (fill in): `dotnet test` output: ________; manual review of `CourseOffering.cs` against each acceptance criterion: ________

- API manual checks were performed before the latest enrollment-status contract change. Current regression coverage verifies ineligible candidates are waitlisted, skipped while retaining their position, and promoted when eligible.
- Your own Swagger check (fill in): ________
