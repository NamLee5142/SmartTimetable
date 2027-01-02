# Architecture decision records

Each record describes one decision, the alternatives and the consequences. If a decision changes, add a new record at the end and mark the old one as superseded.

| No. | Decision | Status |
|---|---|---|
| [ADR-001](#adr-001) | Modular monolith | Accepted |
| [ADR-002](#adr-002) | Angular and ASP.NET Core | Accepted |
| [ADR-003](#adr-003) | SQLite as the database | Accepted |
| [ADR-004](#adr-004) | Windows Service hosting | Accepted |
| [ADR-005](#adr-005) | OR-Tools CP-SAT for scheduling | Accepted |
| [ADR-006](#adr-006) | Background scheduling jobs | Accepted |
| [ADR-007](#adr-007) | Immutable published timetables | Accepted |
| [ADR-008](#adr-008) | Spreadsheet-like timetable workspace | Accepted |
| [ADR-009](#adr-009) | Offline runtime | Accepted |
| [ADR-010](#adr-010) | Tested backup and recovery | Accepted |
| [ADR-011](#adr-011) | Centralized academic governance | Accepted |
| [ADR-012](#adr-012) | Teachers submit Teacher Requests | Accepted |
| [ADR-013](#adr-013) | Academic Manager as the only required approver | Accepted |
| [ADR-014](#adr-014) | Only approved constraints reach the solver | Accepted |
| [ADR-015](#adr-015) | Append-only approval and audit history | Accepted |
| [ADR-016](#adr-016) | School rules separate from teacher constraints | Accepted |
| [ADR-017](#adr-017) | Flag ceremony and class meeting as activity subjects | Accepted |
| [ADR-018](#adr-018) | Excel import and export in the first release | Accepted |
| [ADR-019](#adr-019) | Effective dates and published snapshots | Accepted |
| [ADR-020](#adr-020) | Solver prototype before the user interface | Accepted |

<a id="adr-001"></a>

## ADR-001: Modular monolith

*Accepted, 2026-12-24*

**Context**

The system serves one small high school and runs on one Windows machine. It is built and maintained by a very small team.

**Decision**

Build one deployable ASP.NET Core application with internal modules: API, domain, application, infrastructure and scheduling. The domain does not depend on EF Core or the API.

**Alternatives considered**

- **Microservices:** add network calls, deployment and monitoring work with no benefit at this scale.
- **A single unstructured project:** faster to start, but business rules and solver code become hard to test separately.

**Consequences**

- One process to install, run and back up.
- Module boundaries rely on project references and review, not on the network.
- The solver shares the machine with the API, so its CPU use must be limited.

<a id="adr-002"></a>

## ADR-002: Angular and ASP.NET Core

*Accepted, 2026-12-24*

**Context**

The product needs form-heavy screens, a timetable grid, and a backend that can host a solver and run as a Windows service.

**Decision**

Use Angular with TypeScript for the frontend and ASP.NET Core with C# for the backend. The backend serves the built frontend files. Node.js is only a build tool.

**Alternatives considered**

- **React or Vue:** also suitable, but would need more library choices for routing, forms and structure.
- **A Python backend:** has good OR-Tools support, but Windows service hosting and packaging are less direct.
- **A desktop application:** cannot be used from other computers through a browser.

**Consequences**

- One origin for UI and API, which keeps cookie authentication simple.
- Two toolchains are needed during development.
- No Node.js is needed on the school's machine.

<a id="adr-003"></a>

## ADR-003: SQLite as the database

*Accepted, 2026-12-24*

**Context**

The application must work offline, be easy to install and be easy to back up. There are many readers but few people writing at the same time.

**Decision**

Store data in one SQLite file on the host's local disk, accessed through EF Core. Other computers only use the API and never open the file.

**Alternatives considered**

- **PostgreSQL or SQL Server:** stronger concurrency, but the school would have to install and maintain a database server.
- **Files such as Excel or JSON:** no transactions, keys or constraints.

**Consequences**

- No database server to install.
- Only one writer at a time, so write transactions must stay short.
- Backups must use SQLite's backup mechanism instead of copying a live file.
- Some migrations rebuild tables, and triggers must then be recreated.

<a id="adr-004"></a>

## ADR-004: Windows Service hosting

*Accepted, 2026-12-24*

**Context**

The host is a Windows PC at the school. The application should be available after a restart without anyone signing in.

**Decision**

Host the ASP.NET Core application as a Windows Service, installed by an Inno Setup installer.

**Alternatives considered**

- **IIS:** more components to install and configure.
- **A console program started by the user:** stops when the user signs out.
- **Docker:** an extra dependency that school staff would have to maintain.

**Consequences**

- Starts with Windows and can be restarted automatically.
- The service account needs the right permissions on data, log and backup folders.
- The first release supports Windows only.

<a id="adr-005"></a>

## ADR-005: OR-Tools CP-SAT for scheduling

*Accepted, 2026-12-24*

**Context**

Timetabling combines many mandatory rules with preferences. The result must respect every mandatory rule and work offline.

**Decision**

Model the problem with Google OR-Tools CP-SAT in C#. Mandatory rules are constraints and preferences are weighted terms in the objective.

**Alternatives considered**

- **A hand-written heuristic:** can be fast, but cannot prove that no solution exists and is hard to extend.
- **A language model:** cannot guarantee that rules are respected.
- **An online scheduling service:** breaks the offline requirement.

**Consequences**

- The solver distinguishes optimal, feasible, infeasible and unknown results.
- Solve time on realistic data is not known yet and must be measured (see ADR-020).
- The native library must be included in the offline package.
- With a time limit and several workers, the same input may give different valid timetables.

<a id="adr-006"></a>

## ADR-006: Background scheduling jobs

*Accepted, 2026-12-24*

**Context**

Generating a timetable may take much longer than a normal web request.

**Decision**

Run scheduling as persisted jobs inside the same application. The UI polls the status and can cancel. Each semester has at most one queued or running job.

**Alternatives considered**

- **Solving inside the HTTP request:** fails on timeouts and closed browsers.
- **A message broker with a separate worker:** unnecessary for one machine.

**Consequences**

- Job status, input and result are kept.
- Jobs interrupted by a restart are marked as failed, never as completed.
- The solver needs a time limit and a worker limit so that the application stays responsive.

<a id="adr-007"></a>

## ADR-007: Immutable published timetables

*Accepted, 2026-12-24*

**Context**

Teachers rely on the published timetable. Silent changes would cause confusion and make past timetables unreliable.

**Decision**

Never edit a published timetable. A correction is a new version that is reviewed, approved and published again. Database triggers block changes to published content.

**Alternatives considered**

- **Editing in place with an audit log:** simpler, but teachers cannot tell which version they saw.
- **Enforcing this only in application code:** one bug could change history.

**Consequences**

- Every published version can be identified and viewed later.
- Even a small correction goes through the full approval steps.
- Triggers must be covered by tests.

<a id="adr-008"></a>

## ADR-008: Spreadsheet-like timetable workspace

*Accepted, 2026-12-24*

**Context**

Schools commonly prepare timetables as a grid. A generated timetable still needs manual adjustment.

**Decision**

Provide a grid in which the Academic Manager edits drafts, swaps two lessons in one step and parks lessons in an unscheduled tray. Clashes are blocked immediately. Structural problems, such as gaps, are shown and must be fixed before review.

**Alternatives considered**

- **Block every violation at each step:** a nearly full timetable could hardly be edited.
- **Allow everything and check only at the end:** clashes would build up unnoticed.
- **A commercial spreadsheet component:** heavy and not needed for a fixed grid.

**Consequences**

- Drafts may be temporarily incomplete, and the UI must show this clearly.
- Swapping requires clearing both slots first because of the unique indexes.
- Teachers have read-only access.

<a id="adr-009"></a>

## ADR-009: Offline runtime

*Accepted, 2026-12-24*

**Context**

The school may have an unreliable Internet connection, and the data concerns its staff.

**Decision**

Require no Internet access after installation. Do not use CDN files, remote fonts, telemetry, cloud login or online license checks.

**Alternatives considered**

- **Cloud hosting:** easier remote access, but adds cost and an Internet dependency.
- **Optional online features:** easy to depend on by accident.

**Consequences**

- All assets and native libraries are part of the installer.
- Updates are installed manually.
- Offline operation must be tested with the network disabled.

<a id="adr-010"></a>

## ADR-010: Tested backup and recovery

*Accepted, 2026-12-24*

**Context**

All data is in one file on one machine, so a disk failure or a mistake could lose everything.

**Decision**

Provide manual and scheduled backups using SQLite's backup mechanism. Restore validates the backup, saves the current database first and is recorded in a log outside the database.

**Alternatives considered**

- **Copying the database file:** can produce an inconsistent copy while the application is running.
- **Leaving backups to school staff:** unlikely to be done reliably.

**Consequences**

- Restore is a tested feature, not only a document.
- Restoring replaces the audit log, which is why an external log is needed.
- Backups contain personal data and must be protected. Whether to encrypt them is still open.

<a id="adr-011"></a>

## ADR-011: Centralized academic governance

*Accepted, 2026-12-24*

**Context**

Scheduling decisions need one clearly responsible role. Technical administration is a different responsibility.

**Decision**

The Academic Manager owns the business workflow. The System Administrator manages accounts and operations and receives no business permissions. Nobody can change their own roles.

**Alternatives considered**

- **An administrator with all permissions:** convenient, but mixes technical and business responsibility.
- **Approval by each department:** more steps than a small school needs.

**Consequences**

- Authorization uses permissions checked by the backend, not role names or hidden buttons.
- A single administrator could still create another account, so role changes are audited.

<a id="adr-012"></a>

## ADR-012: Teachers submit Teacher Requests

*Accepted, 2026-12-24*

**Context**

Teachers have scheduling needs, but direct edits by many people would conflict with each other.

**Decision**

Teachers submit structured Teacher Requests and never edit the timetable. A rejected Teacher Request is final, and the teacher submits a new one. It is independent of the Timetable Review and has its own states.

**Alternatives considered**

- **Teachers edit cells directly:** causes conflicts and unclear responsibility.
- **Free-text messages:** cannot be checked or passed to the solver.

**Consequences**

- Each Teacher Request type needs a defined data format.
- Every submission and decision is kept.
- The first complete demo does not depend on this feature.

<a id="adr-013"></a>

## ADR-013: Academic Manager as the only required approver

*Accepted, 2026-12-24*

**Context**

In a small school the same person usually prepares and finalizes the timetable.

**Decision**

Require approval only from the Academic Manager. Review, approval and publication remain separate, recorded actions. The Principal has read-only access.

**Alternatives considered**

- **Mandatory approval by the Principal:** adds a waiting step that was not asked for.
- **Publishing directly from a draft:** too easy to publish by mistake.

**Consequences**

- The workflow is short.
- There is no second person check, so the history of actions is important.
- Adding a second approver later would change the workflow.

<a id="adr-014"></a>

## ADR-014: Only approved constraints reach the solver

*Accepted, 2026-12-24*

**Context**

A Teacher Request is a wish. Treating every wish as a rule could make the timetable impossible.

**Decision**

Pass only active, approved constraints to the solver. The Academic Manager decides whether each one is mandatory or a preference, and its weight. The solver never weakens a mandatory constraint.

**Alternatives considered**

- **Use all Teacher Requests as preferences:** hides decisions inside the solver.
- **Drop mandatory constraints automatically when there is no solution:** breaks approved commitments without anyone noticing.

**Consequences**

- When no timetable is possible, a person must decide what to change.
- Constraints are versioned. Changing one revokes the old version and keeps it in the history.

<a id="adr-015"></a>

## ADR-015: Append-only approval and audit history

*Accepted, 2026-12-24*

**Context**

The school must be able to see who decided what, when and why.

**Decision**

Store decisions on Teacher Requests, Timetable Reviews and audit events as append-only records protected by triggers. Returning a timetable or withdrawing an approval requires a reason.

**Alternatives considered**

- **Store only the latest status:** loses the reasons and earlier rounds.
- **Event sourcing for the whole system:** more complex than needed.

**Consequences**

- The history grows over time and needs indexes.
- Passwords, tokens and unnecessary personal data must never be written to it.
- Someone with direct access to the database file could still alter it.

<a id="adr-016"></a>

## ADR-016: School rules separate from teacher constraints

*Accepted, 2026-12-24*

**Context**

Some rules belong to the whole school and not to any teacher. A constraint that always needs a Teacher Request cannot store them.

**Decision**

Store configurable school rules separately, per semester. Rules that always apply, such as no clashes, are implemented in code.

**Alternatives considered**

- **Create artificial Teacher Requests for school rules:** misleading history.
- **Make every rule configurable:** users could switch off rules that must always hold.

**Consequences**

- The solver input combines assignments, school rules and approved constraints.
- A new kind of rule still needs code in both the solver and the validator.

<a id="adr-017"></a>

## ADR-017: Flag ceremony and class meeting as activity subjects

*Accepted, 2026-12-24*

**Context**

Flag ceremony and class meeting take up time for classes and teachers. Their time can differ between schools. A teacher has only one academic subject, but homeroom teachers also lead these activities.

**Decision**

Model them as two subjects of the kind *activity*. They are assigned and scheduled like other lessons, but do not count as a second subject for the teacher. They can be pinned to a slot.

**Alternatives considered**

- **Fixed slots in code:** not flexible enough.
- **Reserved empty slots:** would not show that the teacher is busy.

**Consequences**

- The clash rules also cover activities.
- A whole-school flag ceremony needs a way to pin all classes at once.

<a id="adr-018"></a>

## ADR-018: Excel import and export in the first release

*Accepted, 2026-12-24*

**Context**

Eighty classes with about a dozen subjects each means roughly 1,000 teaching assignments. Typing them by hand is not realistic, and schools print and share timetables.

**Decision**

Support import with a preview and errors for each row, then save everything in one transaction. Support export and printing by class and by teacher.

**Alternatives considered**

- **Manual entry only:** discourages schools from trying the system.
- **CSV only:** simpler, but character encoding often causes problems with Vietnamese text in Excel.
- **Import the valid rows and skip the rest:** leaves incomplete data that is hard to notice.

**Consequences**

- Import must apply the same rules as the API.
- ClosedXML reads and writes the files (approved 2027-01-02). It is MIT-licensed, works offline and does not need Microsoft Excel.
- Uploaded files need limits on type and size.

<a id="adr-019"></a>

## ADR-019: Effective dates and published snapshots

*Accepted, 2026-12-24*

**Context**

A new timetable is usually published before the day it takes effect. Names and assignments may change after publication.

**Decision**

Give each published version an effective date and store a copy of its class, subject, teacher, room and time details. The version in force is the latest one whose effective date has been reached. Published versions are never deleted.

**Alternatives considered**

- **Replace the old version at publication:** leaves no official timetable until the new one starts.
- **Read names from current data:** past timetables would change.
- **Change the status with a daily job:** fails if the machine is off.

**Consequences**

- The old timetable stays in force until the new one starts.
- An earlier version can be copied into a new draft if something goes wrong.
- Some data is stored twice on purpose.

<a id="adr-020"></a>

## ADR-020: Solver prototype before the user interface

*Accepted, 2026-12-24*

**Context**

The largest uncertainty is whether the solver can produce good timetables for 40 to 80 classes in acceptable time on a school PC.

**Decision**

Build and measure a solver prototype with generated data and an independent validator in Sprint 2, before accounts and screens.

**Alternatives considered**

- **Follow the order of the screens:** a serious solver problem would appear only after most of the work is done.
- **Assume performance is sufficient:** no evidence.

**Consequences**

- The model can still be changed cheaply if results are poor.
- Visible screens arrive later.
- Generated data may differ from real school data, so a pilot is still required.
