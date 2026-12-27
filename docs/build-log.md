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
