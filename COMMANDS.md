# Commands

Run everything from the repo root (`Training_Rework/`).

## Tests

| What | Command |
|---|---|
| All tests (frontend + backend) | `npm run tests` |
| Only frontend tests | `npm run test:mobile` |
| Only backend tests | `npm run test:backend` |

The backend tests need Docker Desktop running (they start their own throwaway database). They can run while the backend is running.

## Database (Docker)

| What | Command |
|---|---|
| Start the database | `docker compose up -d` |
| Start and wait until it's ready | `docker compose up -d --wait` |
| Stop it (data is kept) | `docker compose stop` |
| Stop and remove the container (data is kept) | `docker compose down` |
| Check whether it's running | `docker compose ps` |
| Show its logs | `docker compose logs -f db` |

## Fill the database with test data

```
dotnet run --project Backend -- seed
```

This creates the user from `.env` (`SEED_USERNAME`, `SEED_PASSWORD`, `SEED_FULL_NAME`) with the exercises, the program and the 4 workouts listed in `Backend/Data/DevSeed.cs`. Running it again only adds what's missing, and sets the password to the one in `.env`.

## Start over with an empty database

```
docker compose down -v
docker compose up -d --wait
dotnet run --project Backend -- seed
```

`-v` deletes the data volume. The next time the backend starts, it creates all the tables again from the migrations.
