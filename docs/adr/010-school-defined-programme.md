# ADR 010 — The school sets hours and required documents

- Status: Accepted
- Date: 2026-11-30

## Context

The first architecture treated category B hours and required documents as unknown legal facts. Programme minutes were left empty, and document types were inactive suggestions, until someone verified the regulation.

That blocks a driving school from finishing setup, and it answers the wrong question. The school decides how it tracks training. Algerian texts are a useful starting point for the form, not a rule compiled into the application.

The arrêté of 3 March 2024 sets a national training programme of 30 hours of theory and 30 hours of practice for category B. Driving schools commonly collect a residence certificate, a copy of the national identity card, a blood-group card, a birth-certificate extract, a medical certificate, identity photos, and a sworn statement. The Interior Ministry's licence-deposit list overlaps that file and also mentions a tax stamp and an application form. Law 26-09 of 12 May 2026 mentions a medical certificate and negative drug-screening analyses.

## Decision

Setup asks the administrator to confirm category B hours and the candidate document checklist. The form opens with:

- 30 hours of theory and 30 hours of practice
- a lesson length of 60 minutes
- the school-file documents above checked as mandatory
- parental authorization and drug screening present and unchecked

The administrator can change any value, remove a document, or add one before saving. Settings edits the same data later. A later change creates a new programme version. Existing enrolments keep the version they were opened on.

Eligibility uses only the saved programme. The application does not compare it with a regulation and does not refuse a custom hour total.

The tax stamp and the daïra application form are not candidate documents. Simulator time is not a separate quota in the first release. The school can count a simulator session as an ordinary practical lesson if that is how it teaches.

## Consequences

- Category B remains seed data. Nothing in the eligibility code treats its code as special.
- Tests cover the proposed defaults and a school that unchecks a document or types different hours.
- The short note on the setup screen names the defaults as a proposal, so a school does not mistake them for a locked official package.
