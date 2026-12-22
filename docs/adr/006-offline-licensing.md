# ADR 006 — Offline licence file

- Status: Accepted
- Date: 2026-11-30

## Context

The commercial model is a paid one-time licence. Installation, activation, and daily use must work without a network. There is no subscription check and no vendor account on the school PC.

The approved technical policy is one perpetual licence for one computer, with a vendor-issued replacement file when the hardware changes. Transfer pricing, upgrade entitlement, and support duration are still open commercial questions. A school can try the whole application for 7 days before it needs a licence (see architecture.md section 9).

## Decision

The vendor tool `AutoEcole.LicenceIssuer` signs a versioned payload with a private key that is not part of the school installer and not stored in git. The desktop application embeds only the public key.

The payload includes the product id, licence id, licensee name, issue time, a format version, and a machine fingerprint (Windows machine GUID plus system volume serial). Verification runs locally on startup.

A missing, tampered, or foreign-fingerprint file leaves the app on the setup and activation screens. Operational modules stay closed.

Replacing a computer means importing a newly signed file. The previous local row is marked replaced. The application does not call a service to count transfers.

Development and test builds use a test key pair under `tests/`. Production signatures use another key.

## Consequences

- Someone with the school binaries can see the public key. The licence file is not a secrecy mechanism. It is a tamper-evident token.
- The issuer tool is an internal deliverable of milestone M3.
- Open commercial questions can be added as new payload fields later. Existing files remain readable through the format version.
- No phone-home code is added "just in case".
