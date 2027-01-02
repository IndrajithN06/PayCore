# Demo script (about 5 minutes)

Rehearse it once before showing anyone. Steps 2 to 6 and the decline were run in a browser on
2027-01-02, with a local stand-in for sign-in.

## Before
Internet connection (sign-in uses Supabase) and Docker running.

    pwsh scripts/local-db.ps1
    dotnet run --project backend/src/PayCore.Api
    cd frontend; npm start                          # second terminal

## 1. Sign in (30 s)
Open http://localhost:4200 and sign in. The first time, enter a business name.

> "Supabase checks the password. My API verifies the token and looks up the merchant in its own
> database, so the browser never chooses which merchant it is."

## 2. Create a payment (45 s)
Payments, **New payment**, amount `2000`, **Create payment**. It shows `Created`.

> "No money has moved. The request carries an idempotency key, so a retry cannot create a second
> payment while the form is open."

## 3. Authorize (30 s)
Press **Authorize**. Status `Authorized`, outstanding ₹2,000, ledger empty.

> "This is a hold, not a movement of money, so nothing is posted. The bank is a simulation."

## 4. Capture part of it (60 s)
Enter `1200`, press **Capture**. Status `Captured`, released ₹800, outstanding ₹0.

## 5. Show the ledger (60 s)
Provider clearing: debit ₹1,200. Merchant payable: credit ₹1,200.

> "Debits equal credits. The posting and the status change are saved in one transaction, the
> database refuses an unbalanced posting, and my API cannot edit or delete these rows."

## 6. Void another payment (45 s)
Create a payment of `500`, **Authorize**, **Void**. Status `Voided`, released ₹500, ledger empty.

## 7. If there is time
- A third payment, **Simulate a decline**: status `Failed` with a reason.
- Overview page: counts and captured total.
- `dotnet test backend/PayCore.slnx`, and open a concurrency test in `CaptureAndLedgerTests.cs`.

## Say what it is not
- "The bank is simulated. With a real provider I would save the attempt before calling it and
  recover unknown outcomes, because its work and my transaction cannot commit together."
- "Only payment creation replays a response; a repeated capture gets 409."
- "Refunds and webhooks are modelled or planned, not built."
