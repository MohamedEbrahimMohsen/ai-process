---
name: dotnet-feature
description: "AI guide for building features in Mohamed's exact DDD/CQRS style using ArabDT.Extensions.Core + ArabDT.Extensions.DDD, MediatR 13, FluentValidation 12, EF Core 10, .NET 10. Use this skill whenever the user asks to add a feature, create a command/query/handler/entity/repository, scaffold a use case, wire up CQRS, or build anything in a project using ArabDT.Extensions. Also trigger when the user says \"create handler\", \"add entity\", \"new command\", \"new query\", \"add repository\", \"scaffold feature\", \"DDD pattern\", or shares a domain model and asks how to implement it."
---
 
Target stack: .NET 10 · EF Core 10 · MediatR 13 · FluentValidation 12 · ArabDT.Extensions.Core/DDD
 
---
 
## 1. Non-Negotiable Style Rules
 
Apply everywhere, every file, no exceptions.
 
### Namespaces — always file-scoped
```csharp
// ✅
namespace BoardManagement.Tenant.Domain.Entities;
// ❌
namespace BoardManagement.Tenant.Domain.Entities { }
```
 
### Types
- Commands and queries: `sealed record` — classes PROHIBITED
- Validators: `sealed class` — separate file from command, same folder
- Handlers: `sealed class`
- Value objects: `sealed record` (simple) or class with behavior
- Result types: `sealed record` (simple) or `sealed class` (rich)
### Class Definition Style
Opening brace inline. Wrap params only when > ~120 chars.
```csharp
// short
public sealed class CreateTenantHandler(ITenantRepository repo) : IRequestHandler<CreateTenantCommand, TenantResult>
 
// long — wrap params, brace on same line as last param
public sealed class CreateTenantHandler(
    ITenantRepository tenantRepository,
    ICurrentUserService currentUserService,
    ILocalizer localizer) : IRequestHandler<CreateTenantCommand, TenantResult>
```
 
### No Comments
Zero comments unless the WHY is a hidden invariant. Never explain what code does.
 
### No Long Files
~80–100 lines max. Extract to extensions, generators, or helpers. One responsibility per file.
 
### Properties / Computed Members — inline
```csharp
public bool IsExpired => ExpiresAt < DateTimeOffset.UtcNow;
public decimal AmountDue => Amount + ServiceFees;
```
 
### LINQ / Fluent Chains — new line per operator
```csharp
return subscriptions
    .Where(x => x.IsActive())
    .Select(TenantResultGenerator.Generate)
    .ToList();
```
 
### Switch Expressions — always expression form
```csharp
return status switch
{
    TenantStatus.Active => "Active",
    TenantStatus.Suspended => "Suspended",
    _ => "Unknown",
};
```
 
### Collections — use `[]`
```csharp
public List<TenantSubscription> Subscriptions { get; init; } = [];
```
 
### ConfigureAwait — always on every await
```csharp
var tenant = await tenantRepository.GetByIdAsync(id, ct).ConfigureAwait(false);
```
 
### DateTime — ALWAYS DateTimeOffset, NEVER DateTime
```csharp
// ✅
public DateTimeOffset CreatedAt { get; init; }
// ❌
public DateTime CreatedAt { get; init; }
```
 
---
 
## 2. Naming Reference
 
| Thing | Convention | Example |
|-------|-----------|---------|
| File | PascalCase | `CreateTenantHandler.cs` |
| Namespace | file-scoped, mirrors folder | `namespace BoardManagement.Tenant.Application.Commands.CreateTenant;` |
| Command | `[Verb][Noun]Command` sealed record | `CreateTenantCommand` |
| Query | `[Verb][Noun]Query` sealed record | `GetTenantsQuery` |
| Handler | `[Verb][Noun]Handler` sealed class | `CreateTenantHandler` |
| Validator | `[Command]Validator` sealed class, separate file | `CreateTenantValidator` |
| API input | `[Feature]Request` sealed record | `CreateTenantRequest` |
| CQRS output | `[Noun]Result` sealed record or class | `TenantResult`, `TenantAdminResult` |
| Result generator | `[Noun]ResultGenerator` static class | `TenantResultGenerator` |
| Entity | PascalCase class | `Tenant`, `TenantSubscription` |
| Value object | `sealed record` | `TenantAddress` |
| Enum | PascalCase | `TenantStatus` |
| Enum extensions | `[Enum]Extensions` static class, same file as enum | `TenantStatusExtensions` |
| Domain extensions | `[Entity]Extensions` static class | `TenantSubscriptionExtensions` |
| Repo interface | `I[Entity]Repository : IRepository<T>` | `ITenantRepository` |
| Repo impl | `[Entity]Repository : Repository<T>` | `TenantRepository` |
| Error code const | SCREAMING_SNAKE_CASE string value | `"TENANT_NOT_FOUND"` |
| Error codes class | `ErrorCodes` flat static, comment-grouped | `ErrorCodes.TenantNotFound` |
| Policy names | `DefaultCodes` static class, PascalCase | `DefaultCodes.AdminTenantsRead` |
| DbSet | plural PascalCase, `{ get; set; }` | `public DbSet<Tenant> Tenants { get; set; }` |
| Private ctor | `private Entity(Guid id, Guid? createdBy)` | `private Tenant(Guid id, Guid? createdBy)` |
| Factory method | `static [Entity] Create(...)` | `Tenant.Create(...)` |
| Domain method | verb, mutates state, sets UpdationDate | `tenant.Suspend()`, `tenant.Update(name)` |
 
**PROHIBITED names**: `DTO`, `Response` (for CQRS outputs), `Model` (for results), `Service` (for use-case logic).
 
---
 
## 3. Project & Folder Structure
 
```
BoardManagement/
├── BoardManagement.Modules.Tenant/
│   ├── Domain/
│   │   ├── Entities/           Tenant.cs, TenantSubscription.cs …
│   │   ├── ValueObjects/       TenantAddress.cs …
│   │   ├── Enums/              TenantEnums.cs (enum + extensions same file)
│   │   ├── Extensions/         TenantSubscriptionExtensions.cs
│   │   ├── Repositories/       ITenantRepository.cs, ITenantSubscriptionRepository.cs
│   │   └── Exceptions/         (domain BusinessRuleViolationException only)
│   │
│   ├── Application/
│   │   ├── Commands/
│   │   │   └── CreateTenant/
│   │   │       ├── CreateTenantCommand.cs
│   │   │       ├── CreateTenantValidator.cs
│   │   │       └── CreateTenantHandler.cs
│   │   ├── Queries/
│   │   │   └── GetTenants/
│   │   │       ├── GetTenantsQuery.cs
│   │   │       └── GetTenantsHandler.cs
│   │   ├── Shared/
│   │   │   ├── Results/        TenantResult.cs, TenantResultGenerator.cs
│   │   │   └── Context/        IAppDbContext.cs
│   │   ├── Exceptions/
│   │   │   └── ErrorCodes.cs
│   │   └── DependencyInjection.cs
│   │
│   └── Infrastructure/
│       ├── Data/
│       │   └── Context/        AppDbContext.cs  ← SHARED; all modules add DbSets here
│       ├── Repositories/       TenantRepository.cs, TenantSubscriptionRepository.cs
│       └── DependencyInjection.cs
│
└── BoardManagement.API/        ← ALL controllers live here only
    ├── Controllers/            TenantsController.cs
    ├── Resources/              Messages.ar.resx, Messages.en.resx
    └── Program.cs
```
 
**No test projects generated. Ever.**
 
---
 
## 4. Domain Layer
 
### 4.1 Entity Base Classes (from ArabDT.Extensions.DDD)
 
| Class | Inherits | Adds |
|-------|----------|------|
| `Entity(Guid id)` | — | `Id`, `IsDeleted`, `SoftDelete()`, domain events |
| `AuditEntity(Guid id, Guid? createdBy)` | `Entity` | `CreatedBy`, `CreationDate`, `UpdatedBy`, `UpdationDate` |
| `AggregateRoot(Guid id, Guid? createdBy)` | `AuditEntity` | aggregate boundary marker |
 
Use `AggregateRoot` for top-level aggregates. `AuditEntity` for child entities needing audit. `Entity` for simple children.
All entities implement `ISoftDeletable` — call `.SoftDelete()`, never set `IsDeleted` directly.
 
### 4.2 Aggregate Root
 
```csharp
namespace BoardManagement.Tenant.Domain.Entities;
 
public class Tenant : AggregateRoot
{
    public LocalizedText Name { get; private set; } = default!;
    public string Slug { get; private set; } = default!;
    public TenantStatus Status { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public List<TenantSubscription> Subscriptions { get; private set; } = [];
 
    private Tenant(Guid id, Guid createdBy) : base(id, createdBy) { }
 
    public static Tenant Create(LocalizedText name, string slug, Guid ownerUserId, Guid createdBy)
        => new(Guid.NewGuid(), createdBy)
        {
            Name = name,
            Slug = slug,
            OwnerUserId = ownerUserId,
            Status = TenantStatus.Active,
        };
 
    public void Update(LocalizedText name, string slug)
    {
        Name = name;
        Slug = slug;
        UpdationDate = DateTimeOffset.UtcNow;
    }
 
    public void Suspend()
    {
        if (Status == TenantStatus.Suspended)
            throw new BusinessRuleViolationException(ErrorCodes.TenantAlreadySuspended);
        Status = TenantStatus.Suspended;
        UpdationDate = DateTimeOffset.UtcNow;
    }
 
    public void Activate()
    {
        Status = TenantStatus.Active;
        UpdationDate = DateTimeOffset.UtcNow;
    }
}
```
 
Rules:
- Private constructor. `static Create(...)` is the only way to construct from application code.
- All state changes through named domain methods. Direct property mutation from handlers is PROHIBITED.
- Methods that mutate state MUST set `UpdationDate = DateTimeOffset.UtcNow`.
- `DateTimeOffset` everywhere — `DateTime` is PROHIBITED.
### 4.3 Child Entity
 
```csharp
namespace BoardManagement.Tenant.Domain.Entities;
 
public class TenantSubscription : AuditEntity
{
    public Guid TenantId { get; private set; }
    public Guid SubscriptionTierId { get; private set; }
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public SubscriptionStatus Status { get; private set; }
 
    private TenantSubscription(Guid id, Guid createdBy) : base(id, createdBy) { }
 
    public static TenantSubscription Create(
        Guid tenantId, Guid tierId, DateTimeOffset startsAt, DateTimeOffset expiresAt, Guid createdBy)
        => new(Guid.NewGuid(), createdBy)
        {
            TenantId = tenantId,
            SubscriptionTierId = tierId,
            StartsAt = startsAt,
            ExpiresAt = expiresAt,
            Status = SubscriptionStatus.Active,
        };
 
    public bool IsExpired() => ExpiresAt < DateTimeOffset.UtcNow;
}
```
 
### 4.4 Value Objects
 
```csharp
// Domain/ValueObjects/TenantValueObjects.cs
namespace BoardManagement.Tenant.Domain.ValueObjects;
 
public sealed record TenantAddress(string Country, string City);
public sealed record TenantContact(string Email, string? Phone)
{
    public bool HasPhone => !string.IsNullOrWhiteSpace(Phone);
}
```
 
### 4.5 LocalizedText (from ArabDT.Extensions.DDD)
 
Every bilingual field MUST use `LocalizedText`. Plain `string` for bilingual fields is PROHIBITED.
 
```csharp
// Entity property
public LocalizedText Name { get; private set; } = default!;
 
// Construct — both required; throws if either is empty
var name = new LocalizedText(arabic: "مجلس الإدارة", english: "Board of Directors");
 
// EF mapping — ALWAYS use ConfigureLocalized, never inline OwnsOne
builder.ConfigureLocalized(x => x.Name);
builder.ConfigureLocalized(x => x.Description);
 
// Client-facing result — active language only
Name = entity.Name.Localized()   // resolves from Accept-Language header
 
// Admin-facing result — expose both
NameArabic = entity.Name.Arabic,
NameEnglish = entity.Name.English,
```
 
Never call `.Localized()` in an admin result. Never return raw `LocalizedText` in a client result.
 
### 4.6 Enums + Extensions (same file)
 
```csharp
// Domain/Enums/TenantEnums.cs
namespace BoardManagement.Tenant.Domain.Enums;
 
public enum TenantStatus { Active, Suspended, Terminated }
public enum SubscriptionStatus { Active, Expired, Cancelled }
 
public static class TenantStatusExtensions
{
    public static bool IsOperational(this TenantStatus status)
        => status is TenantStatus.Active;
 
    public static string ToDisplayString(this TenantStatus status)
        => status switch
        {
            TenantStatus.Active => "Active",
            TenantStatus.Suspended => "Suspended",
            TenantStatus.Terminated => "Terminated",
            _ => "Unknown",
        };
}
```
 
### 4.7 Domain Extensions (complex calculations only)
 
```csharp
// Domain/Extensions/TenantSubscriptionExtensions.cs
namespace BoardManagement.Tenant.Domain.Extensions;
 
public static class TenantSubscriptionExtensions
{
    public static int DaysRemaining(this TenantSubscription sub)
        => Math.Max(0, (int)(sub.ExpiresAt - DateTimeOffset.UtcNow).TotalDays);
 
    public static bool IsAboutToExpire(this TenantSubscription sub, int thresholdDays = 7)
        => !sub.IsExpired() && sub.DaysRemaining() <= thresholdDays;
}
```
 
### 4.8 Domain Exception — domain layer only
 
```csharp
// throw inside entity/domain methods only; never from handlers
throw new BusinessRuleViolationException(ErrorCodes.TenantAlreadySuspended);
```
 
### 4.9 Repository Interface
 
```csharp
// Domain/Repositories/ITenantRepository.cs
namespace BoardManagement.Tenant.Domain.Repositories;
 
// Simple — generic base covers everything
public interface ITenantRepository : IRepository<Tenant> { }
 
// With custom queries — only add what base cannot express
public interface ITenantSubscriptionRepository : IRepository<TenantSubscription>
{
    Task<List<TenantSubscription>> GetExpiredAsync(CancellationToken ct);
    Task<TenantSubscription?> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct);
}
```
 
`IRepository<T>` provides: `GetAllAsync`, `GetByIdAsync`, `AddAsync`, `AddRangeAsync`,
`Update`, `UpdateRange`, `Delete`, `DeleteRange`, `FindAsync`, `FirstOrDefaultAsync`,
`FindPaginatedAsync`, `CountAsync`, `SaveChangesAsync`.
Only add custom methods when base methods genuinely cannot express the query.
 
---
 
## 5. Application Layer
 
### 5.1 ErrorCodes — Flat Static Class
 
Single flat class. No nesting. Group with comment separators only.
 
```csharp
// Application/Exceptions/ErrorCodes.cs
namespace BoardManagement.Tenant.Application.Exceptions;
 
public static class ErrorCodes
{
    // TENANTS
    public const string TenantNotFound = "TENANT_NOT_FOUND";
    public const string TenantSlugTaken = "TENANT_SLUG_TAKEN";
    public const string TenantAlreadySuspended = "TENANT_ALREADY_SUSPENDED";
    public const string TenantAlreadyActive = "TENANT_ALREADY_ACTIVE";
 
    // SUBSCRIPTIONS
    public const string SubscriptionNotFound = "SUBSCRIPTION_NOT_FOUND";
    public const string SubscriptionExpired = "SUBSCRIPTION_EXPIRED";
 
    // AUTH
    public const string UserNotAuthenticated = "USER_NOT_AUTHENTICATED";
    public const string InsufficientPermissions = "INSUFFICIENT_PERMISSIONS";
}
```
 
### 5.2 Command
 
```csharp
// Application/Commands/CreateTenant/CreateTenantCommand.cs
namespace BoardManagement.Tenant.Application.Commands.CreateTenant;
 
public sealed record CreateTenantCommand(
    string NameArabic,
    string NameEnglish,
    string Slug,
    Guid OwnerUserId
) : IRequest<TenantResult>;
```
 
### 5.3 Query
 
```csharp
// Application/Queries/GetTenants/GetTenantsQuery.cs
namespace BoardManagement.Tenant.Application.Queries.GetTenants;
 
public sealed record GetTenantsQuery(
    string? Search,
    TenantStatus? Status,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<PageData<TenantResult>>;
```
 
### 5.4 Validator (separate file, same folder as command)
 
```csharp
// Application/Commands/CreateTenant/CreateTenantValidator.cs
namespace BoardManagement.Tenant.Application.Commands.CreateTenant;
 
public sealed class CreateTenantValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantValidator()
    {
        RuleFor(x => x.NameArabic)
            .ValidateRequired(ErrorCodes.TenantNameRequired)
            .ValidateOnlyArabicText(ErrorCodes.TenantNameMustBeArabic)
            .ValidateMaxLength(200, ErrorCodes.TenantNameTooLong);
 
        RuleFor(x => x.NameEnglish)
            .ValidateRequired(ErrorCodes.TenantNameRequired)
            .ValidateOnlyEnglishText(ErrorCodes.TenantNameMustBeEnglish)
            .ValidateMaxLength(200, ErrorCodes.TenantNameTooLong);
 
        RuleFor(x => x.Slug)
            .ValidateRequired(ErrorCodes.TenantSlugRequired)
            .ValidateMaxLength(100, ErrorCodes.TenantSlugTooLong);
 
        RuleFor(x => x.OwnerUserId).ValidateRequired(ErrorCodes.OwnerRequired);
    }
}
```
 
**FluentValidationHelper extensions (from ArabDT.Extensions.Core)**
 
| Extension | Use Case |
|-----------|----------|
| `ValidateRequired(errorCode?)` | string?, Guid, int, IFormFile? |
| `ValidateMaxLength(max, errorCode?)` | string |
| `ValidateMinLength(min, errorCode?)` | string |
| `ValidatePositive(errorCode?)` | numeric |
| `ValidateGreaterThanZero(errorCode?)` | numeric |
| `ValidateMax(max, errorCode?)` | numeric |
| `ValidateMin(min, errorCode?)` | numeric |
| `ValidateEmail(errorCode?)` | string |
| `ValidateUrl(errorCode?)` | string |
| `ValidateOnlyNumbers(errorCode?)` | string |
| `ValidateOnlyEnglishText(errorCode?)` | string |
| `ValidateOnlyArabicText(errorCode?)` | string |
| `ValidateImageExtensions(errorCode?)` | IFormFile |
| `ValidateMaxFileSize(bytes, errorCode?)` | IFormFile |
| `ValidateDateRequired(errorCode?)` | DateOnly/DateTimeOffset |
| `ValidateListContainOneItem(errorCode?)` | collection |
 
Use these over raw `.NotEmpty()` / `.Must()` wherever they fit.
 
### 5.5 Command Handler
 
```csharp
// Application/Commands/CreateTenant/CreateTenantHandler.cs
namespace BoardManagement.Tenant.Application.Commands.CreateTenant;
 
public sealed class CreateTenantHandler(
    ITenantRepository tenantRepository,
    ICurrentUserService currentUserService) : IRequestHandler<CreateTenantCommand, TenantResult>
{
    public async Task<TenantResult> Handle(CreateTenantCommand request, CancellationToken ct)
    {
        var userId = currentUserService.UserId
            ?? throw new UnauthorizedCoreException(ErrorCodes.UserNotAuthenticated);
 
        var slugTaken = await tenantRepository
            .FirstOrDefaultAsync(x => x.Slug == request.Slug, ct)
            .ConfigureAwait(false);
 
        if (slugTaken is not null)
            throw new ConflictCoreException(ErrorCodes.TenantSlugTaken);
 
        var name = new LocalizedText(arabic: request.NameArabic, english: request.NameEnglish);
        var tenant = Tenant.Create(name, request.Slug, request.OwnerUserId, userId.Value);
 
        await tenantRepository.AddAsync(tenant, ct).ConfigureAwait(false);
        await tenantRepository.SaveChangesAsync(ct).ConfigureAwait(false);  // ← ALWAYS in handler
 
        return TenantResultGenerator.Generate(tenant);
    }
}
```
 
### 5.6 Query Handler
 
```csharp
// Application/Queries/GetTenants/GetTenantsHandler.cs
namespace BoardManagement.Tenant.Application.Queries.GetTenants;
 
public sealed class GetTenantsHandler(
    ITenantRepository tenantRepository,
    ILocalizer localizer) : IRequestHandler<GetTenantsQuery, PageData<TenantResult>>
{
    public async Task<PageData<TenantResult>> Handle(GetTenantsQuery request, CancellationToken ct)
    {
        Expression<Func<Tenant, bool>>? filter = null;
        if (request.Search is not null || request.Status.HasValue)
        {
            filter = x =>
                (request.Search == null || x.Name.Arabic.Contains(request.Search) || x.Name.English.Contains(request.Search)) &&
                (request.Status == null || x.Status == request.Status);
        }
 
        Func<IQueryable<Tenant>, IOrderedQueryable<Tenant>> orderBy = localizer.IsCurrentLanguageArabic
            ? q => q.OrderBy(x => x.Name.Arabic)
            : q => q.OrderBy(x => x.Name.English);
 
        var page = await tenantRepository
            .FindPaginatedAsync(request.PageNumber, request.PageSize, ct, filter, orderBy: orderBy)
            .ConfigureAwait(false);
 
        return new PageData<TenantResult>(
            page.Items.Select(TenantResultGenerator.Generate).ToList(),
            page.PageNumber, page.PageSize, page.TotalItems);
    }
}
```
 
Handler rules:
- `sealed class`. No `try`/`catch`. Throw core exceptions directly.
- `SaveChangesAsync` called **once in handler** after all mutations — never inside repo CRUD methods.
- `.ConfigureAwait(false)` on every `await`.
- `ICurrentUserService.UserId` null-checked with `UnauthorizedCoreException`.
- `ILocalizer` injected when language-aware ordering or message resolution needed.
### 5.7 Results
 
```csharp
// Client-facing — .Localized() on all LocalizedText fields
public sealed record TenantResult(
    Guid Id,
    string Name,          // ← entity.Name.Localized()
    string Slug,
    string Status,
    DateTimeOffset CreatedAt
);
 
// Admin-facing — both language values, no .Localized()
public sealed record TenantAdminResult(
    Guid Id,
    LocalizedText Name,
    string Slug,
    string Status,
    DateTimeOffset CreatedAt
);
```
 
### 5.8 Result Generator (when mapping is non-trivial)
 
```csharp
// Application/Shared/Results/TenantResultGenerator.cs
namespace BoardManagement.Tenant.Application.Shared.Results;
 
public static class TenantResultGenerator
{
    public static TenantResult Generate(Tenant tenant)
        => new(tenant.Id, tenant.Name.Localized(), tenant.Slug,
               tenant.Status.ToString(), tenant.CreationDate);
 
    public static TenantAdminResult GenerateAdmin(Tenant tenant)
        => new(tenant.Id, tenant.Name.Arabic, tenant.Name.English,
               tenant.Slug, tenant.Status.ToString(), tenant.CreationDate);
}
```
 
### 5.9 Application Exceptions (from ArabDT.Extensions.Core) — reuse only
 
No `try`/`catch`. Throw directly. `ExceptionMiddleware` catches and formats.
 
| Exception | HTTP | When |
|-----------|------|------|
| `UnauthorizedCoreException(code)` | 401 | no authenticated user |
| `ForbiddenCoreException(code)` | 403 | authenticated but lacks permission |
| `NotFoundCoreException(code)` | 404 | entity not found |
| `ConflictCoreException(code)` | 409 | duplicate / concurrency conflict |
| `BadRequestCoreException(code, context?)` | 400 | general bad input |
| `BusinessRuleViolationCoreException(code, context?)` | 400 | business rule violation |
| `ApplicationValidationCoreException(code)` | 422 | validation (auto from pipeline) |
| `RateLimitExceededCoreException(code)` | 429 | rate limit |
| `InternalServerErrorCoreException(code)` | 500 | unexpected |
| `BusinessRuleViolationException(code)` | — (domain only) | inside entity domain methods |
| `InfrastructureCoreException(errorCode)` | 500, masked | infrastructure unhandled failures only |
 
NEVER create a new exception class for a status code already in this list.
 
With context dict:
```csharp
throw new BadRequestCoreException(ErrorCodes.DownPaymentTooLow,
    context: new Dictionary<string, object> { ["minimum"] = plan.MinimumDownPayment });
```
 
### 5.10 IAppDbContext Interface
 
Application layer MUST depend on `IAppDbContext`, never on concrete `AppDbContext`.
 
```csharp
// Application/Shared/Context/IAppDbContext.cs
namespace BoardManagement.Application.Shared.Context;
 
public interface IAppDbContext
{
    DbSet<Tenant> Tenants { get; set; }
    DbSet<TenantSubscription> TenantSubscriptions { get; set; }
    DbSet<SubscriptionTier> SubscriptionTiers { get; set; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
```
 
### 5.11 DependencyInjection.cs (Application)
 
```csharp
namespace BoardManagement.Tenant.Application;
 
public static class DependencyInjection
{
    public static IServiceCollection AddTenantApplication(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly()));
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly());
        return services;
    }
}
```
 
---
 
## 6. Infrastructure Layer
 
### 6.1 Repository Implementation
 
```csharp
// Simple — generic base covers everything
namespace BoardManagement.Tenant.Infrastructure.Repositories;
 
public class TenantRepository(AppDbContext context)
    : Repository<Tenant>(context), ITenantRepository { }
 
// With custom queries
public class TenantSubscriptionRepository(AppDbContext context)
    : Repository<TenantSubscription>(context), ITenantSubscriptionRepository
{
    public async Task<List<TenantSubscription>> GetExpiredAsync(CancellationToken ct)
        => await FindAsync(
            x => x.ExpiresAt < DateTimeOffset.UtcNow && x.Status == SubscriptionStatus.Active,
            ct, asNoTracking: true)
            .ConfigureAwait(false);
 
    public async Task<TenantSubscription?> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct)
        => await FirstOrDefaultAsync(
            x => x.TenantId == tenantId && x.Status == SubscriptionStatus.Active, ct)
            .ConfigureAwait(false);
}
```
 
`Repository<T>` base provides: `GetByIdAsync`, `GetAllAsync`, `FindPaginatedAsync`, `FindAsync`,
`FirstOrDefaultAsync`, `CountAsync`, `AddAsync`, `AddRangeAsync`, `Update`, `UpdateRange`,
`Delete`, `DeleteRange`, `SaveChangesAsync`, `_dbSet`, `_context`.
 
**`AddAsync`/`Update`/`Delete` do NOT call `SaveChangesAsync`. Call it once in the handler.**
 
### 6.2 AppDbContext — Single Shared Context
 
ONE `AppDbContext` for ALL modules. Per-module DbContext subclasses are PROHIBITED.
 
```csharp
// Infrastructure/Data/Context/AppDbContext.cs
namespace BoardManagement.Infrastructure.Data.Context;
 
public class AppDbContext(
    DbContextOptions<AppDbContext> options,
    IMediator? mediator = null,
    ICurrentUserService? currentUserService = null)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    // ✅ Always { get; set; } — expression-bodied => Set<T>() is PROHIBITED
    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<TenantSubscription> TenantSubscriptions { get; set; }
    public DbSet<SubscriptionTier> SubscriptionTiers { get; set; }
    public DbSet<FeatureEntitlement> FeatureEntitlements { get; set; }
 
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ConfigureTenants(modelBuilder);
        ConfigureSubscriptions(modelBuilder);
        ApplyGlobalSoftDeleteFilters(modelBuilder);
    }
 
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (mediator is not null)
            await DispatchDomainEventsAsync(cancellationToken).ConfigureAwait(false);
 
        SetAuditFields();
        return await base.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
 
    private void SetAuditFields()
    {
        var userId = currentUserService?.UserId;
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<AuditEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreationDate = now;
                entry.Entity.CreatedBy = userId;
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.UpdationDate = now;
                entry.Entity.UpdatedBy = userId;
            }
        }
    }
 
    private async Task DispatchDomainEventsAsync(CancellationToken ct)
    {
        var entities = ChangeTracker.Entries<Entity>()
            .Where(e => e.Entity.DomainEvents.Count != 0)
            .Select(e => e.Entity)
            .ToList();
 
        var events = entities.SelectMany(e => e.DomainEvents).ToList();
        entities.ForEach(e => e.ClearDomainEvents());
 
        foreach (var domainEvent in events)
            await mediator!.Publish(domainEvent, ct).ConfigureAwait(false);
    }
}
```
 
### 6.3 Entity Configuration
 
`ApplyConfigurationsFromAssembly` is PROHIBITED. Apply configs explicitly in named private methods.
 
```csharp
private static void ConfigureTenants(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Tenant>(builder =>
    {
        // LocalizedText — ALWAYS ConfigureLocalized, never inline OwnsOne
        builder.ConfigureLocalized(x => x.Name);
        builder.ConfigureLocalized(x => x.Description);
 
        builder.Property(x => x.Slug).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
 
        builder.HasMany(x => x.Subscriptions)
            .WithOne(x => x.Tenant)
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    });
}
```
 
**EF Core Mapping Rules**
 
| Rule | When |
|------|------|
| `builder.ConfigureLocalized(x => x.Prop)` | ALL `LocalizedText` properties — no exceptions |
| `OwnsOne(x => x.ValueObject)` | simple value objects with no separate table |
| `HasConversion<string>().HasMaxLength(50–100)` | all enums |
| `OnDelete(DeleteBehavior.Restrict)` | default for all FKs |
| `HasQueryFilter(e => !e.IsDeleted)` | every ISoftDeletable entity — in ApplyGlobalSoftDeleteFilters only |
| `HasIndex(...).IsUnique()` | unique business keys |
| `ValueGeneratedNever()` | child entities with manually assigned IDs |
 
### 6.4 Soft-Delete Global Filters — MANDATORY for every entity
 
Never append `.Where(!IsDeleted)` in queries. Global filter is the single enforcement point.
 
```csharp
private static void ApplyGlobalSoftDeleteFilters(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Tenant>().HasQueryFilter(e => !e.IsDeleted);
    modelBuilder.Entity<TenantSubscription>().HasQueryFilter(e => !e.IsDeleted);
    modelBuilder.Entity<SubscriptionTier>().HasQueryFilter(e => !e.IsDeleted);
    // add each new entity here
}
```
 
Use `IgnoreQueryFilters()` only in explicit admin/audit queries with documented reason.
 
### 6.5 DependencyInjection.cs (Infrastructure)
 
```csharp
namespace BoardManagement.Tenant.Infrastructure;
 
public static class DependencyInjection
{
    public static IServiceCollection AddTenantInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(opts =>
            opts.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));
 
        // App layer depends on interface, not concrete
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
 
        // Open-generic: covers any IRepository<T> not explicitly registered
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
 
        // Named repos — only custom-query repositories need explicit registration
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantSubscriptionRepository, TenantSubscriptionRepository>();
 
        services.AddScoped<ICurrentUserService, CurrentUserService>();
 
        return services;
    }
}
```
 
---
 
## 7. API Layer
 
All controllers live in `BoardManagement.API` ONLY. Module projects have NO controllers.
 
### 7.1 DefaultCodes — Policy Names
 
```csharp
// Domain/SharedKernel/DefaultCodes.cs
namespace BoardManagement.Domain.SharedKernel;
 
public static class DefaultCodes
{
    // TENANTS
    public const string AdminTenantsRead = "Admin.Tenants.Read";
    public const string AdminTenantsCreate = "Admin.Tenants.Create";
    public const string AdminTenantsUpdate = "Admin.Tenants.Update";
    public const string AdminTenantsDelete = "Admin.Tenants.Delete";
 
    // SUBSCRIPTIONS
    public const string AdminSubscriptionsRead = "Admin.Subscriptions.Read";
    public const string AdminSubscriptionsManage = "Admin.Subscriptions.Manage";
}
```
 
NEVER use `[Authorize(Roles = "...")]` or raw string literals. Always `[Authorize(Policy = DefaultCodes.Xxx)]`.
 
### 7.2 Request Records (API inputs)
 
API inputs use `Request` suffix. They are separate from MediatR commands.
 
```csharp
public sealed record CreateTenantRequest(
    string NameArabic,
    string NameEnglish,
    string Slug,
    Guid OwnerUserId
);
 
public sealed record UpdateTenantRequest(
    string NameArabic,
    string NameEnglish,
    string Slug
);
```
 
### 7.3 Controller
 
```csharp
// API/Controllers/TenantsController.cs
namespace BoardManagement.API.Controllers;
 
[ApiController]
[Route("api/tenants")]
[Authorize]
public class TenantsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = DefaultCodes.AdminTenantsRead)]
    public async Task<ActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] TenantStatus? status,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(
            new GetTenantsQuery(search, status, pageNumber, pageSize), cancellationToken);
        return Ok(result);
    }
 
    [HttpGet("{tenantId:guid}")]
    [Authorize(Policy = DefaultCodes.AdminTenantsRead)]
    public async Task<ActionResult> GetById(
        [FromRoute] Guid tenantId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetTenantByIdQuery(tenantId), cancellationToken);
        return Ok(result);
    }
 
    [HttpPost]
    [Authorize(Policy = DefaultCodes.AdminTenantsCreate)]
    public async Task<ActionResult> Create(
        [FromBody] CreateTenantRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateTenantCommand(request.NameArabic, request.NameEnglish, request.Slug, request.OwnerUserId),
            cancellationToken);
        return Ok(result);
    }
 
    [HttpPut("{tenantId:guid}")]
    [Authorize(Policy = DefaultCodes.AdminTenantsUpdate)]
    public async Task<ActionResult> Update(
        [FromRoute] Guid tenantId,
        [FromBody] UpdateTenantRequest request,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new UpdateTenantCommand(tenantId, request.NameArabic, request.NameEnglish, request.Slug),
            cancellationToken);
        return Ok(result);
    }
 
    [HttpDelete("{tenantId:guid}")]
    [Authorize(Policy = DefaultCodes.AdminTenantsDelete)]
    public async Task<ActionResult> Delete(
        [FromRoute] Guid tenantId, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteTenantCommand(tenantId), cancellationToken);
        return Ok();
    }
}
```
 
Controller rules:
- Route: lowercase kebab-case plural nouns (`api/tenants`, `api/subscription-tiers`).
- Nested: `api/tenants/{tenantId}/subscriptions`.
- `[Authorize(Policy = DefaultCodes.Xxx)]` on every action.
- Thin: map Request → Command/Query → send → `Ok(result)`. No business logic.
- `[FromBody]` for POST/PUT/PATCH · `[FromRoute]` for path params · `[FromQuery]` for filters.
**REST Method Map**
 
| HTTP | Route | Operation |
|------|-------|-----------|
| GET | `/resources` | list / paginated search |
| GET | `/resources/{id}` | get single |
| POST | `/resources` | create |
| PUT | `/resources/{id}` | full replace |
| PATCH | `/resources/{id}` | partial update |
| DELETE | `/resources/{id}` | delete |
 
### 7.4 Program.cs
 
```csharp
var builder = WebApplication.CreateBuilder(args);
 
builder.Services.AddExtensionsCore();
builder.Services.AddExtensionsCoreMediatR();
builder.Services.AddTenantApplication(builder.Configuration);
builder.Services.AddTenantInfrastructure(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddAuthentication(...);
builder.Services.AddAuthorization(opts =>
{
    opts.AddPolicy(DefaultCodes.AdminTenantsRead, p => p.RequireClaim(...));
});
 
var app = builder.Build();
 
// Middleware order — do not change
app.UseMiddleware<ExceptionMiddleware>();
app.UseMiddleware<AcceptLanguageMiddleware>();
app.UseMiddleware<TraceIdMiddleware>();
app.UseMiddleware<TransactionIdMiddleware>();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
```
 
### 7.5 Localization Resources
 
```
BoardManagement.API/Resources/
├── Messages.ar.resx    ← Arabic strings; key = ErrorCode constant value
└── Messages.en.resx    ← English strings; key = ErrorCode constant value
```
 
Every `ErrorCodes` constant MUST have a matching key in both files.
Messages never hardcoded in C# — resolved via `ILocalizer.GetMessage(code)`.
 
---
 
## 8. Checklist — Adding a New Feature
 
**Domain**
- [ ] Entity extends `AggregateRoot` / `AuditEntity` / `Entity`; private ctor; `static Create(...)`
- [ ] All state changes via named domain methods; methods set `UpdationDate = DateTimeOffset.UtcNow`
- [ ] `LocalizedText` for every bilingual field — no plain `string`
- [ ] Value objects as `sealed record`
- [ ] Enums in `[Entity]Enums.cs`; extensions in same file
- [ ] Complex domain calc in `[Entity]Extensions.cs`
- [ ] Repo interface extends `IRepository<T>`; custom methods only when base is insufficient
- [ ] All date/time: `DateTimeOffset` — no `DateTime`
**Application**
- [ ] `ErrorCodes.cs` — add constants (flat class, SCREAMING_SNAKE_CASE, comment-grouped)
- [ ] Command/Query: `sealed record : IRequest<T>`
- [ ] Validator: separate file, `sealed class : AbstractValidator<T>`, ArabDT validation extensions
- [ ] Handler: `sealed class`, no `try`/`catch`, throws `*CoreException` directly
- [ ] `SaveChangesAsync` called once in handler — never inside repo CRUD methods
- [ ] `ICurrentUserService.UserId` null-checked with `UnauthorizedCoreException`
- [ ] Client-facing results: `.Localized()` on `LocalizedText` fields
- [ ] Admin-facing results: `.Arabic`/`.English` separately; no `.Localized()`
- [ ] `Result` suffix on all CQRS outputs — never `DTO`, `Response`, `Model`
**Infrastructure**
- [ ] Repo: extends `Repository<T>`, implements interface; no `SaveChangesAsync` in CRUD
- [ ] `AppDbContext`: `DbSet<T> Prop { get; set; }` — no `=> Set<T>()`
- [ ] `ConfigureLocalized(x => x.Prop)` for every `LocalizedText` — no inline `OwnsOne`
- [ ] Entity config in named private method — no `ApplyConfigurationsFromAssembly`
- [ ] New entity added to `ApplyGlobalSoftDeleteFilters`
- [ ] `IAppDbContext` registered: `AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>())`
- [ ] Open-generic repo: `AddScoped(typeof(IRepository<>), typeof(Repository<>))`
**API**
- [ ] Controller in `BoardManagement.API` only — no controllers in module project
- [ ] Route: lowercase kebab-case plural noun
- [ ] `[Authorize(Policy = DefaultCodes.Xxx)]` on every action — never role strings
- [ ] Policy constant added to `DefaultCodes`
- [ ] API input: `Request` suffix record; mapped to command/query in controller body
- [ ] Controller thin: map → send → `Ok(result)` only
- [ ] New error codes added to both `Messages.ar.resx` and `Messages.en.resx`
- [ ] Ensure existing unit tests are added, updated, or removed as needed to keep the test suite up to date.
**Cross-cutting**
- [ ] File-scoped namespaces (`namespace X.Y.Z;`) everywhere
- [ ] No file exceeds ~100 lines — extract if needed