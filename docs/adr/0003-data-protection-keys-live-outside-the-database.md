# Data Protection keys live outside the database

Connection tokens are encrypted in the database with ASP.NET Core Data Protection, and the same keys protect the sign-in cookie. The keys could be stored in PostgreSQL next to the tokens, which would leave one thing to back up, but then a leaked database backup would contain both the locks and the keys. We keep them in a directory set by `DataProtection:KeysPath` instead, and the app refuses to start outside development without one.

## Considered Options

- **Keys in the database**: simpler to run, rejected because the encryption would no longer protect a stolen backup.
- **A cloud key vault**: stronger still, rejected as too much to run for one server.

## Consequences

- The directory must be a volume that survives rebuilding the container, readable only by the app. The key files themselves are not encrypted.
- Losing the keys loses no meals, but everybody has to sign in and connect Fitatu and Suunto again.
