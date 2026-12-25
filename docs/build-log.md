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
