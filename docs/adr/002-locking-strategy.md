# ADR-002: Seat Locking Strategy

## Status
Accepted, 2026-12-27

## Context
`POST /api/holds` holds one or more seats for a user, all or nothing. When ticket sales open, hundreds of users try to hold the **same** seats at the same moment. Without protection, the hold flow is a check-then-act race: every request reads the seat as `Available`, every request writes `Held`, and one seat is sold to many people.

This was demonstrated, not assumed (scratch demo, 100 parallel requests for one seat, 30 ms artificial delay):

| Protection | Successful holds | Result |
|---|---|---|
| None (rowversion disabled) | 100 | One seat held by 100 users |
| Rowversion enabled | 1 | 45 concurrency conflicts, 54 rejected by the domain rule |

An in-process `lock` / `SemaphoreSlim` was rejected early: it works only inside one process (breaks with a second instance), `lock` cannot contain `await`, a global lock serializes all sales instead of only requests for the same seat, and it does not protect against writes from other processes. Protection must live in the database.

Two database strategies were implemented and measured: optimistic (rowversion) and pessimistic (`UPDLOCK`).

## Decision
**Pessimistic locking**, with very little work under the lock.

- The hold runs in an explicit transaction (`IUnitOfWork.BeginTransactionAsync`, `ITransaction` adapted by `EfTransaction`).
- Seats are read with `SELECT ... FROM Seats WITH (UPDLOCK, ROWLOCK)`: update locks are held until commit, so a second request for the same seat waits and then sees `Held`. Requests for other seats are not blocked.
- Seats are locked in **ascending Id order** (`OrderBy(s => s.Id)`) so two transactions never wait on each other in a cycle.
- Cheap validation (`new Hold(...)`: empty list, duplicate ids, user id) runs **before** the transaction, so it never holds locks.
- `Seat.Version` (rowversion) stays enabled as a second line of defense. With pessimistic locking it never fires (0 rowversion conflicts measured).
- Error mapping: "seat not available" (`ConflictException`), `DbUpdateConcurrencyException` and SQL error 1205 (deadlock victim) all return **409 Conflict**.
- `READ_COMMITTED_SNAPSHOT` is on (EF turns it on for databases it creates; a migration makes it explicit). Plain reads such as the seat list read the last committed version and do not wait for holds. `UPDLOCK` reads still read current data and wait, so correctness is unchanged.

## Measurements
100 parallel requests for the same seat, integration test, local SQL Server 2025 (all with RCSI on).

| Scenario | Optimistic (rowversion) | Pessimistic (UPDLOCK) |
|---|---|---|
| No delay | 255–335 ms; of 99 × 409, 17–46 were rowversion conflicts | 265–276 ms; 99 × 409 all from the domain rule |
| 30 ms work **after** the availability check | 309–357 ms; 99 rowversion conflicts (wasted work) | 270–291 ms; only the winner pays the delay |
| 30 ms work **before** the check (inside the lock) | 324 ms | **3917 ms** (every request waits for the one ahead) |

Deadlock experiment (40 seat pairs, `[a, b]` vs `[b, a]` at the same moment):

| Lock order | Result |
|---|---|
| Ascending Id (`OrderBy`) | 40 × 201, 40 × 409, no deadlocks |
| Single `IN` query without `OrderBy` | Also no deadlocks (SQL Server seeks in key order: accidental protection, not relied on) |
| Deliberately broken (one query per seat, request order) | 21–28 × 500, 2.9–4 s; after mapping 1205 to 409: 39 of 40 conflicts were deadlock victims |

## Alternatives
- **Optimistic concurrency (rowversion + retry):** No locks, no waiting, no deadlocks. Rejected because contention on popular seats is high by design: almost every losing request does the full work and then fails at `SaveChanges` (99 wasted attempts in the delayed test), and a retry would just repeat the race.
- **Atomic conditional UPDATE (`UPDATE Seats SET Status = 'Held' WHERE Id IN (...) AND Status = 'Available'`, check affected rows):** Fastest and simplest for a single table. Not chosen because the domain rule (`Seat.Hold()`) would move into SQL, and all-or-nothing over several seats plus the `Hold` insert still needs a transaction.
- **Serializable isolation:** Would protect against everything, including phantoms, but takes range locks for every read and greatly increases blocking and conversion deadlocks. Targeted `UPDLOCK` gives the guarantee only where it is needed.
- **In-process lock / SemaphoreSlim:** See Context.

## Consequences
**Benefits**
- Exactly one winner per seat, proven by a 100-request parallel test.
- No wasted work under high contention: losers wait briefly, then fail fast with a domain answer.
- Rowversion conflicts become impossible on this path, so the 409 reason is always meaningful.

**Costs**
- Throughput depends on how long locks are held. Slow work inside the transaction (an external call, a slow query) multiplies latency by the queue length (3917 ms measured). Rule: nothing slow under the lock; payment stays outside the transaction.
- Deadlocks are possible if the lock order is broken; they are mapped to 409 but not retried yet.
- The Api layer knows `SqlException` (provider-specific). Alternative: Infrastructure translates it into its own exception.
- The deadlock regression test detects deadlocks by the 409 `detail` text; a ProblemDetails `code` field would be more robust.

**Open items**
- Automatic retry for transient errors (1205) via an execution strategy: the whole transaction must be the retry unit and the `DbContext` must start clean on each attempt. Postponed.
- Expired holds are not released (`ExpiresAt` is stored but nothing acts on it).
- The 4-seat-per-user limit is a check-then-act on a count (write skew); needs its own lock (for example `UPDLOCK` on a per-user row or `sp_getapplock`).

**Revisit when**
- Contention turns out to be low (most holds are for different seats) → optimistic becomes cheaper.
- Seat holds move to Redis (week 4) → the lock moves with them.
- Work under the lock grows → measure again before accepting it.
