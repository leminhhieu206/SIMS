# APDP — design patterns update

This is an upgrade of the submitted SIMS source, not a separate demo application. It retains ASP.NET Core MVC, EF Core, SQL Server LocalDB, the existing three roles, and the 1,010-record sample CSV. No database schema or migration was changed. The three patterns below are connected to existing runtime paths.

## Implemented patterns

| Category | Pattern | Main file | Actual usage |
|---|---|---|---|
| Creational | Factory Method | `SIMS.Domain/Factories/UserFactory.cs` | `StudentFactory` creates Identity user objects during manual registration and CSV import; `FacultyFactory` creates faculty users during initial seeding. Identity still hashes passwords and assigns roles. |
| Structural | Decorator | `SIMS.Infrastructure/Csv/CsvStudentRepository.cs` | `CachingStudentRepository` wraps `CsvStudentRepository` through `IStudentCsvRepository`. It caches the most recent search for one loaded file. Returned lists are copies; sorting cannot mutate the cache. New uploads get new instances, and the existing per-user upload session expires after 20 minutes. |
| Behavioural | Strategy | `SIMS.Infrastructure/Csv/CsvSortStrategy.cs` | `ICsvSortStrategy` provides a common sort operation. Original order is preserved when requested; insertion sort handles up to 32 matches; merge sort handles more than 32 matches. Both support ascending/descending by ID or name. |
| Data access | Repository and Unit of Work | `SIMS.Persistence/Repositories/GenericRepository.cs`, `UnitOfWork.cs` | Existing SQL Server reads and writes, including confirmed CSV import via `StudentService`. |

The report's original Factory Method and Decorator designs are adapted to the real Identity and uploaded CSV implementation. The original GPA Strategy proposal is replaced by an implemented CSV sorting Strategy: the CSV feature already requires multiple sorting options. The decorator caches queries on an immutable CSV snapshot, not SQL data, so SQL writes do not change its snapshot. The 32-record threshold is a design choice, not a measured optimum. Cache-hit timing measures copying cached results, not a fresh linear scan.

## Refined class diagram (actual pattern relationships)

```mermaid
classDiagram
    class UserFactory {
        <<abstract>>
        +Role
        +CreateUser(identifier, firstName, lastName) AppUser
    }
    UserFactory <|-- StudentFactory
    UserFactory <|-- FacultyFactory
    UserFactory ..> AppUser : creates
    StudentsController --> UserFactory : student factory
    StudentCsvImportService --> UserFactory : student factory
    DbInitializer ..> FacultyFactory : seed
    class IStudentCsvRepository {
        <<interface>>
        +Count
        +Search(query) List~CsvStudent~
    }
    IStudentCsvRepository <|.. CsvStudentRepository
    IStudentCsvRepository <|.. CachingStudentRepository
    CachingStudentRepository --> IStudentCsvRepository : wraps
    CsvStudentRepository --> StudentCsvDataset : delegates
    StudentCsvController --> IStudentCsvRepository : upload snapshot
    class ICsvSortStrategy {
        <<interface>>
        +Sort(results)
    }
    ICsvSortStrategy <|.. MergeSortStrategy
    ICsvSortStrategy <|.. InsertionSortStrategy
    ICsvSortStrategy <|.. OriginalOrderSortStrategy
    StudentCsvDataset ..> CsvSortStrategies : selects
    CsvSortStrategies ..> ICsvSortStrategy : returns
    StudentCsvController ..> StudentCsvFileWriter : exports
    StudentCsvImportService --> IStudentService : saves records
    StudentService ..|> IStudentService
    StudentService --> IUnitOfWork : data access
    UnitOfWork ..|> IUnitOfWork
```

SOLID evidence: SRP (factory creates objects, Identity persists them; CSV repository reads, decorator caches, strategy sorts); OCP (add implementations behind interfaces); LSP (sort strategies respect requested order; repository decorator preserves result contract); ISP (small CSV repository and sorting interfaces); DIP (controller's upload record depends on repository abstraction and sort context invokes the strategy interface; StudentService uses IUnitOfWork).

## New CSV export

Student Management > CSV processing > load sample or upload > search / sort > **Xuất kết quả CSV**. This downloads every matching row, not only the visible 25-row page. The original database CSV export uses the same writer. Files contain StudentId, FullName, Department, DateOfBirth; UTF-8 BOM and CSV quotation protect normal Vietnamese text. Formula-like spreadsheet values receive a leading apostrophe for safe opening; these values are intentionally not an exact round-trip. CSV processing and filtered export do not require saving the rows to SQL Server. Confirmed import remains optional and creates student accounts and records in a transaction.

## Run and verify on Windows

Use Visual Studio 2022 with .NET 8 SDK and SQL Server Express LocalDB. Open `SIMS.sln`, set `SIMS.Web` as startup project. Check the existing connection string in `SIMS.Web/appsettings.json`; the original database name is `SIMSDb`. Back up valuable data first and use a demo database for bulk-import testing. Existing startup migrations and seed behavior are unchanged. From the solution directory:

```powershell
dotnet restore SIMS.sln
dotnet build SIMS.sln
dotnet test SIMS.Tests/SIMS.Tests.csproj --no-build --logger "console;verbosity=normal"
dotnet run --project SIMS.Web
```

For pattern-focused unit tests (no LocalDB needed by this class):

```powershell
dotnet test SIMS.Tests/SIMS.Tests.csproj --filter FullyQualifiedName~DesignPatternTests
```

Added 11 xUnit cases (7 facts and 4 theory rows): two factory cases, two decorator cases, strategy selection, four stable sort comparisons against LINQ, CSV round trip and spreadsheet formula escaping. Together with the original 28 cases, there are 39 source-defined cases by static counting. This does not represent an executed test result. The editing environment has no `dotnet` executable and cannot run Windows LocalDB; build and test are not verified here.

## Live demo checklist

1. Sign in as Administrator. Create a student with a new code and verify its account and role; reject an invalid or duplicate input.
2. Manage a course and class section; assign an eligible student and demonstrate programme mismatch rejection.
3. Sign in as Student and Faculty; test wrong password and Student denial of Administrator pages.
4. Open CSV processing, load the included 1,010-row sample, sort all rows by ID/name (Merge Sort), filter to a small set and sort (Insertion Sort), and note the displayed times. Repeat a query to demonstrate cached search, then upload a new file to reset it.
5. Export the filtered CSV; inspect the record count and contents. Use **Nhập vào danh sách sinh viên**, select a few valid rows, confirm, and refresh the main list. Check for duplicate rejection. Do not import thousands of accounts into a production database just for the demo.
6. Run the full test suite and record actual passed/failed counts; do not use a previous build's results as current evidence.

Update the report and slide diagram to match these actual classes. Declare AI-assisted source changes and only claim individual implementation for work that you actually performed. Commit the verified build to your repository and use that commit for submission and live demo.
