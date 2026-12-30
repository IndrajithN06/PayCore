# Interview notes

Questions asked after each step, with my final answers. Answers are in my own words; "Added" notes are corrections from Claude.

## Phase 1, step 1: solution and folder structure

**Why is the backend split into three projects?**
> Money rules stay separate and the domain layer also stays separate, and there is an infrastructure project as well, for separation of concerns.

Added: `Domain` references nothing, so the compiler stops money rules from depending on the database or web code, and they can be tested alone.

**Where should "you can't refund more than you charged" live, and why?** (asked with a hint, to get at why `Domain` does not depend on `Api`)
> Domain, because the refund rule stays the same no matter who asks.

**What is `GET /health` for?**
> To check if my server's API endpoints are working or crashing.

Added: it only shows that the server is running and answering. It does not prove that other endpoints or the database work.

**Explain the step back.**
> Backend holds the money rules and server, frontend is the merchant dashboard. The Domain layer represents money rules and models, whereas Infrastructure represents database access.

Added: `Api` is the part that receives requests and sends replies. `Infrastructure` will also hold the mock bank connection and the AI calls.

## Phase 1, step 2: payment state machine

**Why is capturing separate from authorizing?** (asked before the code was written)
> Authorized holds the money; Captured takes it. If we take 2k as soon as the customer clicks Pay, the merchant needs to refund the amount if the product is out of stock. Instead they can just void the payment, which releases the authorization.

**A ₹2,000 payment was captured for ₹1,200, then ₹500 was refunded. What is the status, what is the largest refund still allowed, and can the other ₹800 be captured?**
Not answered yet.

**Why is `Status` declared with `private set`, and what could go wrong if it were public?**
Not answered yet.

## PR3: partial capture and authorization release

**A capture request for ₹1,200 times out. What does the payment record at that moment, and why is calling `StartCapture` again refused?**
> When a capture request times out, we record the attempt as unresolved because we don't know whether the provider captured the money. A timeout doesn't mean failure. Calling `StartCapture` again could create another capture while the first one may already have succeeded, resulting in a duplicate capture. We should resolve the existing attempt through provider confirmation or reconciliation before allowing another capture.

Added: nothing is written at the moment of the timeout. The attempt was saved as `Pending` before the provider was called, and it stays that way.

**Release attempt A is refused, you start B, then A reports success. Why do we accept it, when A's late refusal could never change B?**
> We accept A's late success because the provider may have actually released the authorized amount, even though A previously reported refusal. A stale refusal cannot override a newer attempt, but a genuine success from any reference issued by this payment is still financially relevant. We must record that success and count the released amount only once. The system should reflect what actually happened at the provider, not just the status of the latest attempt.

Added: a refusal is a fact about one attempt, while a success is a fact about the whole release. Because A contradicted itself, the domain also returns `NeedsReconciliation`.

## API/dashboard step 1: read endpoints

**Why is the payment store registered as a singleton but `PaymentService` as scoped, and what would happen if the store were scoped?**
Not answered yet.

**Why does the API return DTOs instead of `Payment`?**
Not answered yet.

## Dashboard and payment screens

**Why does the payment list keep its filter and page in the URL rather than only in the component?**
Not answered yet.

**A payment shows a "Succeeded" capture attempt but ₹0 captured. How is that possible?**
Not answered yet.

## Sign-in, merchants and PostgreSQL

**The browser sends a merchant ID with a request. Why must the API ignore it, and how does it know the merchant instead?**
Not answered yet.

**Why can row level security be switched on and still not protect one merchant's data from another here?**
Not answered yet.

## P1: hardening and CI

**The rate limiter is keyed by the user id from the token, or else the IP address. Why must `X-Forwarded-For` not be trusted by default?**
Not answered yet.

**Why does `/health` not check the database, while `/health/ready` does?**
Not answered yet.

## P2 preparation: local database and grants

**Why are the grants in a script you can re-run, instead of inside the migration?**
> Database grants are separated from migrations because the application login and tables must exist before permissions can be assigned. The grants script can also be rerun safely.

Added: a migration runs only once. A grant skipped because the login did not exist yet would never be retried, while the script can bring a new or an old database to the same permissions at any time.

**User secrets already held a connection string. Why was changing it not enough, so that we also added the guard?**
> LocalDatabaseGuard protects against accidentally connecting the Development application to a remote database, even if configuration is overridden.

Added: an environment variable overrides user secrets. Changing a setting fixes today's value; the guard checks every startup. It catches accidents, not a tunnel that listens on `localhost`.
