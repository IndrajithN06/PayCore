# Build log

How PayCore was built with Claude Code: what was asked, proposed and changed.

## Phase 1, step 1: solution and folder structure (2026-12-25)

**Prompt:** a problem statement for a payment gateway (goals, domain, stack, seven phases), asking to start with the folder structure and the `Payment` entity, one step at a time in plan mode. At first I was to write the core payment logic myself.

**Proposed:** `backend/` and `frontend/` in one repo, three backend projects, a `Payment` state machine with one method per action, money as `long` minor units.

**What I changed or pushed back on:**
- **.NET version:** Claude pointed out that .NET 8 was out of support. I chose .NET 10.
- **Pace:** I stopped a command before it ran and asked for an explanation of everything built so far.
- **Working rules:** I changed them so Claude writes all the code and I must be able to explain and defend every line and decision. I also asked for this log, ADRs, interview notes and a `CLAUDE.md`.

**Understanding check:** the first walkthrough was too dense for me. I asked for project references and `Program.cs` in simpler words, then answered the questions one at a time. See `interview-notes.md`.

**Note:** the `Payment` entity and its tests were written before the rules changed. They are held back for step 2, to be reviewed edge cases first.

## Phase 1, step 2: payment state machine (2026-12-27)

**Prompt:** "yes, explain why we need a state machine first", then "keep paise, show rupees, and write the five methods".

**Proposed:** a `Payment` that guards its own state, with edge cases and tests reviewed before the methods were written.

**What I changed or pushed back on:**
- **Amounts:** I asked for rupees instead of paise. Claude compared storing paise, `decimal` rupees and `long` rupees. I chose to keep paise and show rupees, and the tests moved to a ₹2,000 payment.

**Result:** 57 tests pass.

**Understanding check:** I explained why Authorized and Captured are separate (a hold can be voided, with no refund needed). The two end-of-step questions were still open when I asked for the code to be pushed.

## PR3: partial capture and authorization release (2026-12-27)

**Prompt:** a design brief for partial capture with automatic release of the unused hold, design first and approval before code.

**Proposed:** a separate release status, attempt histories, two-step capture, and a reconciliation step. The design took several revisions before approval.

**What I changed or pushed back on:**
- **Invariant:** captured + released + outstanding must equal authorized.
- **Capture timeout:** leaving the payment merely `Authorized` was not enough; an unknown outcome must not be retried blindly.
- **Release attempts:** I asked for references like capture's. Claude then recommended accepting late success from any issued reference, instead of only the current one, and I agreed.
- **Clarifications I asked for:** retry versus resend, attempt history, what happens to a pending retry, late capture success, and two captures that both take money.
- **Wrong amounts:** a wrong-amount capture success is recorded and flagged; a wrong-amount release still throws.

**Found while implementing:** a redelivered refusal or conflicting report would have blocked a reconciled payment again. Claude added tests that failed, then fixed it.

**Result:** 112 tests pass (the earlier 57, with updated calls, and 55 new).

## PR3 review and scope split (2026-12-28)

**Context:** PR3 was committed locally. I held the push to deal with a limitation Claude reported: conflicting capture reports are not all preserved.

**Proposed:** design amendments only, no code. Claude found that reconciliation also depended on the order reports arrived in.

**What I changed or pushed back on:**
- **Money figures:** reported amounts, unresolved risk and confirmed amounts must be kept apart.
- **Duplicates:** without provider event IDs, the same amount twice cannot be told apart, and the design must say so.
- **Scenarios I asked about:** a higher lookup after confirmation, success after a reversal, reversal of a clean capture, over-return after a partial refund.
- **Refunds:** I asked how `Refund` and a provider refund report avoid counting one refund twice. Claude said its addendum could not guarantee that and proposed a two-step refund.

**Decision:** I moved all of Amendment 4, including two-step refunds and reversals, to PR4. PR3 stays as committed.

**Known limitations left in PR3:** conflicting reports are not all kept and their order matters; releases can be resent while flagged; reversals need a flagged payment; refunds ignore reversals and have no identifier.

## Phase API/dashboard, step 1: read endpoints (2026-12-28)

**Prompt:** a plan for the API and Angular phase, reviewed and amended before approving step 1.

**Proposed:** list and details endpoints over an in-memory store, Development sample data, and API integration tests.

**What I changed or pushed back on (in the plan):**
- **Dashboard totals:** no refund figure until PR4; the captured total is labelled as gross.
- **Payment details:** no `amountRefunded` until refunds are tracked reliably.
- **Tests and rules:** stable ordering for equal times, exact status names, and more error and boundary tests.
- **Create:** left without idempotency for now, documented as a temporary limitation.

**Result:** 29 API tests and the 112 domain tests pass.

## Dashboard and payment screens, steps 2 to 6 (2026-12-28)

**Prompt:** finish the API and the Angular dashboard in one cycle, integrated and runnable locally.

**Proposed and built:** create and summary endpoints, three screens on the real API, tests and a browser check.

**What I changed:** I replaced the step-by-step plan with a single cycle, and connected the screens to the API directly, without a mock stage.

**Found while building:**
- A malformed request returned 500 in Development; a test caught it.
- Full ids hid table columns on desktop and phone; screenshots showed it, although the automated checks passed.

**Result:** 112 domain, 51 API and 31 frontend tests pass.

## Visual redesign of the dashboard (2026-12-28)

**Prompt:** restyle the working Angular app as a professional fintech product, with no functional changes.

**Built:** design tokens, shared component styles, a navigation shell with icons, redesigned screens, and an activity timeline on payment details that uses only recorded times.

**Result:** 36 frontend tests pass. No backend code or dependencies changed.

## Supabase sign-in, merchants and PostgreSQL (2026-12-29)

**Prompt:** authentication, merchant isolation and database persistence in one cycle, to be deployed later with free tools.

**Built:** Supabase sign-in and registration, token verification, onboarding and roles, EF Core mapping and migration, a limited database role, and tests against a real PostgreSQL.

**Found while building:**
- A test helper was compiled into the production build.
- After a rejected session refresh, the "session ended" message never appeared; a browser run showed it.
- A vulnerable indirect package was flagged by the build and pinned to a fixed version.

**Not verified:** nothing has run against a real Supabase project. The browser runs used a local stand-in for Supabase Auth.

## Real Supabase setup and layout changes (2026-12-29)

**Done:** a Supabase project was configured, the migration and the API's database role applied, and two merchants created through the app. One could not see the other's payment, and the data survived an API restart.

**What I changed or pushed back on:**
- **Design:** I asked for better typography and for titles to stay on screen.
- **Scrolling:** the first attempt did not feel good on my screen, so I asked for it to follow how a product like Razorpay lays out its dashboard. It now has one top bar and one scrollbar.

**Still open:** token expiry against the real project, and a security review.

## P1: close the core (2026-12-30)

**Prompt:** approval of roadmap revision 2 with ten decisions, and to start P1 only.

**Built:** continuous integration, security headers, a request size limit, rate limiting, opt-in proxy headers, a database readiness check and a written security review.

**What I decided:** demo-only access for visitors; immutable ledger; manual review for contradictory provider reports; local Docker database for development; Gemini off by default.

**Result:** 112 domain, 118 API and 71 frontend tests pass. CI had not yet run on GitHub.

**Afterwards:** CI passed on pull request 2, which was merged. I ran the live token-expiry check
against the Supabase project and reported it done.

## P2 preparation (2026-12-30)

**Prompt:** plan P2 before building it, then start with preparation only.

**Proposed:** an order of eight small branches, and five open decisions. The plan pointed out that
authorization had no "sent, outcome unknown" state.

**What I decided and added:** approved the direction and D1 to D5. I added requirements for database
permissions, recovery and idempotency, authorization, auditing, local development and Git, and a
rule that nothing is pushed until I have tested it. Deployment moved after the core work.

**Built:** a Docker database with a setup script, grants that can be run again, a guard against using
a remote database in Development, and these records.

**Found while building:** the first readiness call took over five seconds with `localhost`; using
`127.0.0.1` brought it to about three.

**Result:** 112 domain and 133 API tests pass.

## P2 idempotency (2027-01-01)

**Prompt:** design production-quality idempotency, plan only.

**Proposed:** several revisions with leases, fencing, provider recovery and a check-status endpoint,
followed by failing tests for them.

**What I changed:** I pushed on provider consistency, ledger constraints, conflicting reports,
discarding a pending request and race safety. Then I changed the goal to an MVP I can demonstrate
within two days, and deferred the recovery features.

**Built:** idempotent payment creation in one transaction, the key table, and the dashboard reusing
the key on a retry. The larger tests were trimmed to match.

**Result:** 112 domain, 153 API and 73 frontend tests pass.

## MVP: authorize and void (2027-01-02)

**Prompt:** approval of the first branch, with a fix to the retry message, then prepare this one.
No added scope.

**Built:** an in-process mock bank, authorize and void endpoints, 409 for refused or losing
commands, and buttons on the payment screen.

**Result:** 112 domain, 163 API and 77 frontend tests pass.

## MVP: capture and ledger (2027-01-02)

**Prompt:** capture with a basic double-entry ledger, atomic, reusing the domain, no added scope.

**Built:** capture endpoint, ledger with a balance trigger, ledger view and capture form. Sample
data now posts its captures too.

**Result:** 115 domain, 185 API and 80 frontend tests pass. Not tried in a browser: Supabase was
unreachable.

## MVP: freeze and hand-over (2027-01-02)

**Prompt:** freeze features; write the README, a demo script and a deployment report.

**Built:** documentation only. The API was published and started in Production mode locally.

**Not done:** browser test, CI and deployment; GitHub and Supabase were unreachable.

## MVP: release (2027-01-03)

**Prompt:** drive the release: connectivity, real sign-in, one pull request per branch, merge only
with my approval.

**Done:** the end-to-end browser test passed with a sign-in stand-in while the network was down.
Real Supabase sign-in, session restore and reload were then checked. The three code branches were
pushed, passed CI and were merged one at a time.

**Found along the way:** the network passed IPv6 but not IPv4, which GitHub and Supabase need.
