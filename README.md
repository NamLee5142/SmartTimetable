# SmartTimetable

[![CI](https://github.com/NamLee5142/SmartTimetable/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/NamLee5142/SmartTimetable/actions/workflows/ci.yml)

An offline-first application that helps a high school create, review and publish its weekly timetable.

> **Status:** early development. The Academic Manager can enter school years, semesters, weekly periods, subjects, rooms, teachers, classes, teaching assignments, pinned lessons and school rules, and can read the audit log. Administrators manage accounts and roles. The solver prototype creates valid timetables for generated schools of up to 80 classes, but it is not connected to the entered data yet, so the application is not usable at a school.

## Planned features

- Manage teachers, classes, subjects, rooms, sessions and teaching assignments.
- Import school data from Excel.
- Generate a draft timetable automatically with a constraint solver.
- Edit drafts in a grid with clash detection, lesson swapping and an unscheduled tray.
- Review, approve and publish timetables, with a full version history.
- Export and print timetables by class and by teacher.
- Let teachers submit Teacher Requests (scheduling adjustments) for the Academic Manager to review.
- Run on one Windows PC without Internet access, with optional access over the school network.

## How it works

```mermaid
flowchart LR
    A[School data] --> S[Solver]
    R[School rules] --> S
    T[Approved teacher constraints] --> S
    S --> V[Independent validator]
    V --> D[Draft]
    D --> E[Review and approval]
    E -->|Returned with a reason| D
    E --> P[Published version]
```

The solver only creates drafts. A person always reviews, approves and publishes the timetable, and a published version is never edited.

## Technology

| Area | Choice |
|---|---|
| Frontend | Angular, TypeScript |
| Backend | ASP.NET Core Web API, C# |
| Database | SQLite, Entity Framework Core |
| Scheduling | Google OR-Tools CP-SAT |
| Tests | xUnit, Angular test tooling |
| Deployment | Windows Service, Inno Setup |
| CI | GitHub Actions |

The reasons behind these choices are in the [architecture decision records](docs/architecture/decisions.md).

## Build and test

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), version 10.0.400 or later, and [Node.js](https://nodejs.org) 22.22.3+, 24.15+ or 26+.

Backend:

```powershell
dotnet build -c Release
dotnet test -c Release
```

Run the API, then open <http://localhost:5080/health>, which answers `Healthy`:

```powershell
dotnet run --project src/backend/SmartTimetable.Api
```

The API listens on this computer only. The database and log files are kept in `data` during development and in `C:\ProgramData\SmartTimetable` otherwise. Set `Storage:DataDirectory` to use another folder. The database is created and upgraded when the API starts.

Create a migration after changing the data model:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/backend/SmartTimetable.Infrastructure --output-dir Persistence/Migrations
```

Frontend:

```powershell
cd src/frontend/smarttimetable-web
npm ci
npm run build
npm test -- --watch=false
npm start
```

`npm start` serves the frontend at <http://localhost:4200> and passes calls to `/api` on to the API, so run the API in a second terminal. The first visit asks you to create the administrator account.

## Solver benchmark

The solver prototype was measured with generated schools, five for each size, in two runs. The independent validator found no violation of a mandatory rule in any timetable.

| Classes | Lessons per week | Time | Peak memory |
|---:|---:|---:|---:|
| 40 | 920 | 1.4–3.7 s | 121 MB |
| 60 | 1,380 | 1.8–3.2 s | 170 MB |
| 80 | 1,840 | 2.3–3.8 s | 214 MB |

Measured on 2026-12-27 with an Intel Core i7-12700H and 4 solver workers. These numbers cover mandatory rules only. Optimizing for preferences will take longer, and real school data may be harder than generated data.

Run it again, where `4` is the number of solver workers:

```powershell
dotnet run -c Release --project tests/SmartTimetable.Benchmarks -- 4
```

## Roadmap

| Sprint | Goal | Status |
|---|---|---|
| 0 | Business rules, architecture and database design | Done |
| 1 | Solution setup and CI | Done |
| 2 | Solver prototype and benchmark | Done |
| 3 | Accounts and permissions | Done |
| 4 | School data and teaching assignments | Done |
| 5 | Excel import | Planned |
| 6 | Automatic scheduling | Planned |
| 7 | Timetable editing | Planned |
| 8 | Approval, publication and export (first demo) | Planned |
| 9 | Teacher Requests | Planned |
| 10 | Windows installer, backup and restore | Planned |
| 11 | Pilot at a school | Planned |
