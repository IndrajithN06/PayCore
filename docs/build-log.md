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
