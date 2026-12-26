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
