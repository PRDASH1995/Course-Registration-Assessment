# Design Specification: Course Waitlist (single offering, .NET)

## 1. Scope and service boundary
The solution uses a .NET 10 class library for enrollment policy and a configurable JSON file store for application state. The
boundary is `CourseOffering`:

| Operation | Returns `EnrollmentResult` with status |
|---|---|
| `Enroll(learnerId)` | `Enrolled`, `Waitlisted` (+position), `AlreadyEnrolled`, `AlreadyWaitlisted`, `InvalidRequest` |
| `Drop(learnerId)` | `Dropped` (+`PromotedLearnerId`), `WithdrawnFromWaitlist`, `NotRegistered`, `InvalidRequest` |
| `Snapshot()` | `OfferingSnapshot`: id, capacity, sorted enrolled, ordered waitlist |

Invalid or repeated learner requests return results, never exceptions. Constructor misuse (blank offering id,
capacity < 1) throws `ArgumentException` / `ArgumentOutOfRangeException`. Out of scope per the brief: frontend, catalog,
payments, identity, multi-term, deployment, new database, configurable policy engine.

## 2. Data model
- `Capacity: int >= 1`.
- `_enrolled: HashSet<string>` (ordinal); `_waitlist: List<string>` (index 0 = front, FIFO).
- `_prerequisites: HashSet<string>` of course ids.
- `completedCourses: Func<string, IEnumerable<string>?>`, an injected lookup standing in for the learner record.

## 3. Invariants (`CheckInvariants()`, used by tests)
1. `enrolled.Count <= Capacity`.
2. No duplicates on the waitlist.
3. No learner is both enrolled and waitlisted.
4. Every enrolled learner was eligible at enrollment/promotion time.
5. After any completed call, a seat is open only if no *eligible* learner is waiting.

## 4. Assumptions and policy
- **Eligibility:** completed all prerequisites (empty prerequisite set = everyone eligible).
- **Ineligible at request time:** added to the waitlist even if a seat is open; never enrolled until all prerequisites are completed.
- **Queue selection:** each open seat goes to the earliest eligible candidate in FIFO order. Ineligible candidates are skipped
  without removal or reordering, so eligible candidates behind them may be promoted first.
- **Status changes:** becoming eligible triggers a seat-filling pass; losing eligibility while enrolled moves the candidate
  to the end of the waitlist, after which eligible waitlisted candidates are considered for the open seat.
  One code path (`FillSeats`) serves both `Drop` and `Enroll`, so the policy is applied consistently.
- **No queue jumping:** `Enroll` runs `FillSeats()` before admitting a newcomer, so a seat left open by a skipped
  learner goes to that learner once eligible again.
- **Drop of a waitlisted learner** removes them without opening a seat (small extension beyond the brief; easy to remove).
- **Idempotency:** repeated enroll -> `AlreadyEnrolled`/`AlreadyWaitlisted`; repeated drop -> `NotRegistered`; neither mutates
  state, and a repeated drop cannot cause a second promotion. `Result.Ok` is true only if state changed as requested.
- **Learner ids:** non-blank strings, compared ordinally, used as given (no trimming/case folding).

## 5. Concurrency and persistence
Every public offering operation runs under one `lock`, including eligibility lookup and promotion. Application use cases serialize state changes and persist snapshots to the configured JSON file. `FillSeats` mutates only after a successful eligibility check; if
the lookup throws, the exception propagates, invariants hold, and no waitlist entry is lost (a drop already applied
stays applied, and the open seat is filled on the next operation).

Tradeoff: running the lookup under the lock serializes requests if it is slow. With a real store, use a transaction
with a row lock on the offering and resolve eligibility before taking it.

## 6. Complexity
Membership and removal on the waitlist are O(n). Fine for one offering.

## 7. HTTP API (thin layer)
`CourseWaitlist.Api` is a minimal API hosting one `CourseOffering` singleton configured from `appsettings.json`. It adds no
business rules: each endpoint calls `Enroll`/`Drop` and maps `EnrollmentStatus` to an HTTP code (Enrolled 201, Waitlisted 202,
Already* 409, InvalidRequest 400, Dropped/Withdrawn 200, NotRegistered 404); ineligible candidates return Waitlisted 202. The body is always the
`EnrollmentResult`, with the status as a string. `PUT /learners/{id}/completed-courses` stores completed courses in a
thread-safe in-memory map (immutable arrays replaced atomically) so eligibility can be exercised from Swagger; it stands in for
the learner record system and is not an identity integration. Concurrency is still governed by the library's single lock.
