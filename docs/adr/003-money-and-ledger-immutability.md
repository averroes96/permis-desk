# ADR 003 — Centimes and an append-only ledger

- Status: Accepted
- Date: 2026-11-30

## Context

Student charges, discounts, partial payments, refunds, and outstanding balances are in the first release. Instructor payments, salaries, and operating expenses are not, but the PRD forbids a model that can only represent student payments. Financial rows must not be silently deleted. Amounts are Algerian dinars.

SQLite has no decimal type. Floating-point money drifts.

## Decision

Amounts are INTEGER centimes (`amount_minor`), with `currency_code = DZD`. One dinar is 100 centimes.

The table `financial_transactions` is the ledger. Implemented kinds are `charge`, `discount`, `payment`, `refund`, and `reversal`. Reserved kinds `instructor_payment`, `salary`, and `expense` are rejected by the application service until a later release.

Each row has an effect, `increase_balance` or `decrease_balance`. The outstanding balance is the sum of the effects. It is not a mutable column.

A correction inserts a `reversal` that references the original row. Each row can be reversed once. SQLite triggers abort `DELETE` and `UPDATE` on `financial_transactions` and on `audit_events`.

Student rows require an `enrolment_id`. The column is nullable so a later expense can exist without an enrolment.

## Consequences

- Receipts are separate rows. Replacing a receipt means a new payment or refund, not an edit.
- Tests can assert balances with integers.
- Cash payments that are whole dinars still store `amount_minor` as dinars times 100.
- Support staff cannot "fix" a figure by editing the database row without disabling the trigger. The supported fix is a reversal.
