# 📸 HƯỚNG DẪN KIẾN TRÚC & DỰ ÁN SNAPLIFE BACKEND

Dự án **SnapLife** là nền tảng Backend API phục vụ mạng xã hội khoảnh khắc bạn bè (Locket-style Moments) kết hợp quản lý chi tiêu thị giác (Visual Expense Tracking). Dự án được xây dựng theo **Onion Architecture chuẩn** trên nền tảng **.NET 8.0**.

---

## 1. Tổng quan Kiến trúc Onion Architecture

Mô hình **Onion Architecture** đặt **Domain Core (`SL.Domain`)** ở trung tâm với **0 phụ thuộc ra ngoài**. Mọi tầng bên ngoài (Application Services, Infrastructure, WebApi) đều trỏ mũi tên phụ thuộc **vào trong** (Dependency Inversion Principle).

```mermaid
flowchart TD
    WebApi["SL.WebApi (Presentation & Composition Root)"]
    Services["SL.Services (Application / Business Logic)"]
    Infra["SL.Infrastructures (EF Core, Identity, Repositories, Security, Storage)"]
    Domain["SL.Domain (Pure Core: Entities, Enums, Ports, VModels, IServices)"]

    WebApi --> Services
    WebApi --> Domain
    WebApi -. "DI Registration only" .-> Infra
    Services --> Domain
    Infra --> Domain
```

### Vai trò 4 tầng chính + Test Project:

| Layer | Vai trò chính | Phụ thuộc Project |
| :--- | :--- | :--- |
| **`SL.Domain`** | **Core trung tâm (100% Pure C#)**: Entities thuần POCO (`Post`, `ExpenseCategory`, `Reaction`, `AppUser`...), Enums (`PrivacyLevel`, `ReactionType`...), Ports/Interfaces (`IPostRepository`, `IUnitOfWork`, `IIdentityService`, `ICurrentUserService`, `ITokenService`, `IFileStorageService`), DTO/VModels, `IServices`, Common (`ResponseResult`, `PaginationModel`, `BaseFilterParams`). | **Không phụ thuộc project/framework nào (0)** |
| **`SL.Services`** | **Application / Business Logic Layer**: Triển khai 7 services (`AuthService`, `PostService`, `ExpenseService`, `ReactionService`, `RelationshipService`, `UserService`, `FileService`), Mappings, và `AddApplicationServices()`. Không biết EF Core hay ASP.NET Core. | Chỉ `SL.Domain` |
| **`SL.Infrastructures`** | **Infrastructure & Adapters**: Triển khai `SnapLifeContext` (EF Core SQL Server), `UnitOfWork`, 7 Repositories, ASP.NET Core Identity (`AspNetUsers`, `AspNetRoles`, `IdentityService`), `JwtTokenService`, `CurrentUserService`, `LocalFileStorageService`, Migrations và `AddInfrastructure()`. | Chỉ `SL.Domain` |
| **`SL.WebApi`** | **Presentation & Composition Root**: Controllers, HTTP-specific Upload models (`IFormFile`), `ErrorHandlerMiddleware`, CORS, JWT Auth, Swagger, và `Program.cs` ghép DI từ `SL.Services` + `SL.Infrastructures`. | `SL.Domain`, `SL.Services`, `SL.Infrastructures` |
| **`SL.Tests`** | **Unit Tests & Architecture Guard Tests (xUnit + Moq)**: Kiểm thử độc lập nghiệp vụ tầng `SL.Services` không cần DB/HTTP và tự động kiểm tra quy tắc phụ thuộc Onion bằng Reflection. | `SL.Domain`, `SL.Services` |

---

## 2. Cấu trúc Thư mục Dự án

```
snaplife-backend/
├── SnapLife.sln
├── SL.Domain/
│   ├── Common/ (Constants, Dummy, Models, Ultilities)
│   ├── Configurations/ (JwtSettings, UploadPathConfiguration...)
│   ├── Entities/ (Common/, AppUser, Post, PostMedia, ExpenseCategory, Reaction, UserRelationship, SysFile...)
│   ├── Enums/ (PrivacyLevel, ReactionType, RelationshipType, RelationshipStatus, NotificationType...)
│   ├── Interfaces/
│   │   ├── Repositories/ (IUnitOfWork, IPostRepository, IExpenseRepository, IReactionRepository, IRelationshipRepository, IUserQueryRepository, IFileRepository, INotificationRepository)
│   │   └── Services/ (ICurrentUserService, IIdentityService, ITokenService, IFileStorageService)
│   ├── IServices/ (IAuthService, IPostService, IExpenseService, IReactionService, IRelationshipService, IUserService, IFileService)
│   └── VModels/ (Expense/, Media/, Post/, Reaction/, SysVModels/, User/)
│
├── SL.Services/
│   ├── DependencyInjection.cs
│   ├── Mappings/ (AuthMappings, PostMappings, ExpenseMappings, ReactionMappings, UserMappings)
│   └── Services/ (AuthService, PostService, ExpenseService, ReactionService, RelationshipService, UserService, FileService)
│
├── SL.Infrastructures/
│   ├── DependencyInjection.cs
│   ├── EntityFramework/ (SnapLifeContext, SeedData/)
│   ├── Identity/ (AspNetUsers, AspNetRoles, IdentityService)
│   ├── Migrations/
│   ├── Persistence/ (UnitOfWork, Repositories/)
│   ├── Security/ (JwtTokenService, CurrentUserService)
│   └── Storage/ (LocalFileStorageService)
│
├── SL.WebApi/
│   ├── Controllers/
│   ├── Middleware/ (ErrorHandlerMiddleware)
│   ├── Models/Media/ (UploadRequests)
│   └── Program.cs
│
└── SL.Tests/
    ├── Architecture/ (DependencyTests)
    └── Services/ (AuthServiceTests, PostServiceTests, FileServiceTests, ExpenseServiceTests)
```

---

## 3. Luồng Xử lý Request–Response (Onion Flow)

```mermaid
sequenceDiagram
    autonumber
    actor Client as Mobile / Web Client
    participant MW as ErrorHandler & JWT Middleware
    participant Ctrl as SL.WebApi (Controller)
    participant Svc as SL.Services (Application Service)
    participant Port as SL.Domain (Port Interfaces)
    participant Infra as SL.Infrastructures (Repositories / Identity / Storage)
    participant DB as SQL Server

    Client->>MW: HTTP Request (Bearer JWT, JSON / Multipart)
    MW->>Ctrl: Forward request
    Ctrl->>Svc: Gọi IService (DTO thuần, không truyền IFormFile)
    Svc->>Port: Gọi ICurrentUserService / IRepository / IUnitOfWork / IIdentityService
    Port-->>Infra: DI resolve implementation tại runtime
    Infra->>DB: EF Core query tối ưu (CountAsync trước Include, Batch Reactions)
    DB-->>Infra: Entities / Read Models
    Infra-->>Svc: Trả kết quả qua Domain types
    Svc-->>Ctrl: VModel / ResponseResult / PaginationModel (PascalCase)
    Ctrl-->>Client: HTTP 200 / 400 / 401 / 403 / 404 JSON
```

---

## 4. Lệnh Build, Test & Migration

```powershell
# Build toàn bộ Solution
dotnet build SnapLife.sln --no-incremental

# Chạy toàn bộ Unit Tests & Architecture Guard Tests
dotnet test SnapLife.sln --verbosity normal

# Khởi chạy API local
dotnet run --project SL.WebApi

# Kiểm tra & áp dụng EF Core Migration
dotnet ef migrations has-pending-model-changes --project SL.Infrastructures --startup-project SL.WebApi
dotnet ef database update --project SL.Infrastructures --startup-project SL.WebApi
```
