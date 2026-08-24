# Plan — Todo API

## Goal
A client can manage todo items over HTTP against the existing `Todo` solution: create a todo by title (server assigns id, creation timestamp, and `IsCompleted = false`), list todos with an optional completion filter, fetch one by id, mark one completed (idempotently), and delete one — with 404 on unknown ids and a localized 4xx error payload on invalid input. Today the solution exposes only the `Samples` scaffold slice and has no todo concept at all.

## Scope
**In:** `TodoItem` aggregate + `ITodoItemRepository`; five MediatR use cases (`AddTodoItem`, `ListTodoItems`, `GetTodoItem`, `CompleteTodoItem`, `DeleteTodoItem`); an in-process singleton `InMemoryTodoItemRepository`; `TodosController`; four error codes with `ar`/`en` resource strings; validator registration in `Todo.Application`; unit tests for the entity, every handler branch, and every validator rule.

**Out:** Entity Framework / SQL Server / any durable store for `TodoItem` (it is deliberately absent from `AppDbContext` and from `ApplyGlobalFilterToIgnoreSoftDeletionInAllQueries`); authentication, authorization policies, a `DefaultCodes` class; auditing (`IAuditableCommand`); caching; messaging; changes to `Program.cs`, `AppDbContext`, `Directory.Packages.props`, `Todo.Tests.csproj`, or the existing `Samples` slice.

**Deferred:**

| Item | Why |
|------|-----|
| `PUT /api/todos/{id}` (edit title) | Not in the request. `Title` is `init`-only until a use case needs it. |
| Reopen / un-complete | Not in the request; would make `Complete()` non-idempotent to test. |
| Pagination + sorting on the list endpoint | Request asks only for the `completed` filter. `IRepository<T>.FindPaginatedAsync` is already implemented on the in-memory store when a slice needs it. |
| Durable persistence for `TodoItem` | Explicitly forbidden by the request ("Do not introduce Entity Framework, SQL…"). |
| Per-user ownership (`CreatedBy`) | No user context exists without authentication; `AuditEntity.CreatedBy` stays `null`. |
| Tests for `InMemoryTodoItemRepository` and `TodosController` | `conventions/dotnet-testing.md` §5 puts repository implementations and controllers explicitly out of scope. |

## Decisions

| # | Question | Decision | Why |
|---|----------|----------|-----|
| 1 | Greenfield or addition? | **Addition.** `Todo/` is a live .NET 10 solution (`Todo.slnx`) with `Todo.Domain`, `Todo.Application`, `Todo.Infrastructure`, `Todo.Api`, `Todo.Tests`, vendored `core-libraries/`, and a working `Samples` vertical slice. Create no projects, no solution file, no csproj edits. | Verified by reading `Todo.slnx`, all five csproj files, and the `Samples` slice end to end. |
| 2 | One slice per plan, but the request has five use cases. | Plan **all five**. They are one vertical slice over one aggregate: they share `TodoItem`, `ITodoItemRepository`, `TodoItemResult`, `TodoItemApplicationErrorCodes`, and `TodosController`. | Splitting them would produce four follow-up plans each re-editing the same three files, and an intermediate API that 404s the resource it just created. Genuinely separable work is listed under Deferred instead. |
| 3 | Entity name — `Todo` collides with the root namespace `Todo`. | **`TodoItem`**, in namespace `Todo.Domain.Todos`. | A type named `Todo` inside namespaces beginning `Todo.` produces CS0118 / silent name-resolution hijacking of every `Todo.Application.*` using directive. The request itself says "Todo item". |
| 4 | Storage mechanism. | `ConcurrentDictionary<Guid, TodoItem>` inside `InMemoryTodoItemRepository`, registered **`AddSingleton`**. | Request forbids EF/SQL/Redis. Singleton is required: scoped would discard every todo at the end of the request that created it. |
| 5 | Repository interface shape. | `ITodoItemRepository : IRepository<TodoItem>` with **no added members**; the class hand-implements all 13 base members. | Skill §4.9 + the hard rule "no repository method the `IRepository<T>` base already covers". Mirrors `ISampleRepository`. Handlers, and their NSubstitute doubles, stay identical in shape to the rest of the codebase. |
| 6 | Repository class name. | `InMemoryTodoItemRepository`, not `TodoItemRepository`. | Deviation from skill naming, taken deliberately: volatility is the single most important fact about this type and must be visible at the call site in `AddInfrastructure`. |
| 7 | 100-line file rule vs. 13 interface members. | Split into two `partial` files: reads and writes. | Skill §1 "No Long Files". A single file lands ~130 lines. |
| 8 | Validation failure HTTP status — request says 400. | **422.** `Core.CQRS.Behaviours.ValidationBehaviour` throws `ValidationBehaviourException`, whose `StatusCode` is `Status422UnprocessableEntity`, and `CoreExceptionMiddleware` writes it verbatim. | Changing it means editing a vendored core library shared by Identity, OTP, and Notifications — a breaking platform change far outside this feature. The requirement's substance ("an appropriate 4xx with useful validation information") is met: the response carries every failing error code and the localized message. Recorded here as a conscious, reviewable deviation. |
| 9 | Todo validators are never executed today. | Add `services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);` to `Todo.Application.DependencyInjection.AddApplication`. | `Core.CQRS.AddCoreCQRS` calls `AddValidatorsFromAssembly(Assembly.GetExecutingAssembly())` — the **Core.CQRS** assembly. No `Todo.Application` validator is registered, so `AddSampleValidator` is dead code today and ours would be too. Skill §5.11 prescribes exactly this line. Side effect: `AddSampleValidator` / `ListSamplesQueryValidator` become live; both are correct and `ListSamplesQueryValidator` has no rules, so no existing behaviour regresses and no existing test breaks. |
| 10 | Is `Title` a `LocalizedText`? | **No** — plain `string`. | The client supplies one title. `LocalizedText` throws unless *both* Arabic and English are non-empty; forcing it would make the documented request contract impossible. Skill §4.5 scopes `LocalizedText` to bilingual fields. Consequence: no `.Localized()` call, and no admin-vs-client result split. |
| 11 | Max title length. | **200** characters. | Matches the skill's own 200-char name ceiling for `CreateTenantValidator`. |
| 12 | Whitespace-only title. | Covered by `ValidateRequired`. | FluentValidation's `NotEmptyValidator` — which `ValidateRequired(string?)` wraps — treats a whitespace-only string as empty. No extra rule, no `.Must(...)`. |
| 13 | Does `Complete()` throw when already completed? | **No.** Early `return` before mutating; `IsCompleted` and `UpdationDate` are left untouched. | Request: "Completing an already completed Todo should not result in an error." No `BusinessRuleViolationCoreException` on this entity as a result. |
| 14 | Delete — soft or hard? | **Hard.** `todoItemRepository.Delete(entity)` removes the dictionary entry. | `Repository<T>.Delete` is `_context.Remove` — hard delete is what `Delete` means in this codebase. Soft delete would require an `!IsDeleted` filter inside the repository, which skill §6.4 says must live in `AppDbContext` — a file `TodoItem` is deliberately absent from. |
| 15 | Delete of a missing id. | Throw `NotFoundCoreException`. | Request demands 404. Diverges from `DeleteNotificationTemplateHandler`, which returns silently; the explicit requirement wins. |
| 16 | Where does the `completed` filter run — repository predicate or handler? | **Handler**, over the result of `GetAllAsync`. | With a substituted `ITodoItemRepository`, a predicate handed to `FindAsync` is never executed, so the two filter-branch tests the request demands would assert nothing. There is no query engine to push down to. `GetAllAsync` returns `List<T>?`, so `?? []` is a real branch and is tested. |
| 17 | Route template. | `[Route("api/todos")]`. | Skill §7.3: lowercase kebab-case plural under `api/`. `SamplesController` uses `[Route("[controller]")]` → `/Samples`; the skill is the authority on style and the request asks for a REST API. |
| 18 | Authorization attributes. | `[AllowAnonymous]` on the controller. No `DefaultCodes`, no `ICurrentUserService` injection. | Request forbids authentication. `SamplesController`'s `[Authorize(Roles = ...)]` is prohibited by the skill, and the skill's `[Authorize(Policy = DefaultCodes.X)]` presupposes a policy model this feature is told not to introduce. `AllowAnonymous` is already used in the repo (`SamplesController.ListSamples`). Deliberate, documented deviation. Injecting `ICurrentUserService` would make every request 401 on `UserId == null`. |
| 19 | Complete-todo route verb. | `POST /api/todos/{todoItemId:guid}/complete`. | A state transition, not a representation replacement. Matches the CQRS command shape (`CompleteTodoItemCommand`) and the skill's `tenant.Suspend()`-style domain action. |
| 20 | Success status codes. | 201 + `Location` on create, 200 on read and complete, 204 on delete. | Request: "Use appropriate HTTP methods and status codes." Skill's blanket `Ok(result)` is overridden here by that explicit requirement. |
| 21 | Does create return the whole todo? | Yes — `TodoItemResult`, not an id-only result like `AddSampleResult`. | Request: "The API should return the created Todo." |
| 22 | Entity base class. | `AuditEntity, IAuditEntity` (mirrors `Sample`), not `AggregateRoot`. | `AggregateRoot` in `Core.DDD` extends `Entity` and carries **no** audit fields; the request needs a creation timestamp. `CreationDate`/`UpdationDate` are set explicitly to `DateTimeOffset.UtcNow` in `Create` because the `AuditEntity` field initializers use `DateTimeOffset.Now`, and the skill mandates UTC. |
| 23 | `ListTodoItemsQueryValidator`? | **Not created.** | `bool? Completed` has no invalid value. An empty validator (as `ListSamplesQueryValidator` is) is a registered no-op and a test with nothing to assert. |
| 24 | Is `TodoItemResultGenerator` warranted? | Yes, one static `Generate`. | Four handlers project the same four fields. Skill names this exact pattern. Per conventions §5 it gets **no** dedicated test (no branching, no `.Localized()`); handler tests cover it. |
| 25 | Test project references. | Unchanged. | `Todo.Tests` references `Todo.Application` + `Todo.Domain`; every planned test lives in those assemblies. `ITodoItemRepository`, `IRepository<T>`, `NotFoundCoreException` all resolve transitively (as `SampleTests` already proves). |

## Existing code touched

| File | Change |
|------|--------|
| `Todo/Todo.Application/DependencyInjection.cs` | Add `using FluentValidation;` and, inside `AddApplication`, one line after `AddMediatR`: `services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);`. Nothing else. |
| `Todo/Todo.Infrastructure/DependencyInjection.cs` | Add `using Todo.Domain.Todos;` and `using Todo.Infrastructure.Todos;`; inside `AddInfrastructure`, before `return services;`, add `services.AddSingleton<ITodoItemRepository, InMemoryTodoItemRepository>();`. Nothing else. |
| `Todo/Todo.Api/Resources/Messages.en.resx` | Append four `<data>` elements (table below), before `</root>`. |
| `Todo/Todo.Api/Resources/Messages.ar.resx` | Append the same four keys with Arabic values, before `</root>`. |

No other existing file is modified. `Program.cs`, `AppDbContext.cs`, every `.csproj`, `Directory.Packages.props`, and the whole `Samples` slice are untouched.

## Files to create

All paths are relative to `d:/Personal/Process/V2/Todo/`. Every file: file-scoped namespace matching its folder, no comments (one exception noted), `DateTimeOffset` only, `[]` for empty collections, `.ConfigureAwait(false)` on every `await` outside test method bodies.

### Domain

| # | Path | Type | Contract |
|---|------|------|----------|
| 1 | `Todo.Domain/Todos/TodoItem.cs` | `public class TodoItem : AuditEntity, IAuditEntity` — `namespace Todo.Domain.Todos;`, `using Core.DDD.Entities;` | `private TodoItem(Guid id) : base(id) { }`<br>`public string Title { get; init; } = default!;`<br>`public bool IsCompleted { get; private set; }`<br>`public static TodoItem Create(string title)`<br>`public void Complete()` — bodies in **Domain behaviour** below. |
| 2 | `Todo.Domain/Todos/ITodoItemRepository.cs` | `public interface ITodoItemRepository : IRepository<TodoItem>` — `namespace Todo.Domain.Todos;`, `using Core.DDD.Repositories;` | Empty body `{ }`. No added members. |

### Application

| # | Path | Type | Contract |
|---|------|------|----------|
| 3 | `Todo.Application/Todos/TodoItemApplicationErrorCodes.cs` | `public static class TodoItemApplicationErrorCodes` — `namespace Todo.Application.Todos;` | Four `public const string` members, values in the **Error codes** table. Mirrors `SampleApplicationErrorCodes`. |
| 4 | `Todo.Application/Todos/Shared/TodoItemResult.cs` | `public sealed record TodoItemResult` — `namespace Todo.Application.Todos.Shared;` | `TodoItemResult(Guid Id, string Title, bool IsCompleted, DateTimeOffset CreatedAt)`. All four fields client-facing; no `LocalizedText`, so no `.Localized()` and no admin variant. |
| 5 | `Todo.Application/Todos/Shared/TodoItemResultGenerator.cs` | `public static class TodoItemResultGenerator` — `namespace Todo.Application.Todos.Shared;`, `using Todo.Domain.Todos;` | `public static TodoItemResult Generate(TodoItem todoItem)` → `new(todoItem.Id, todoItem.Title, todoItem.IsCompleted, todoItem.CreationDate)`. |
| 6 | `Todo.Application/Todos/AddTodoItem/AddTodoItemCommand.cs` | `public sealed record AddTodoItemCommand` — `namespace Todo.Application.Todos.AddTodoItem;`, `using MediatR;` | `AddTodoItemCommand(string Title) : IRequest<TodoItemResult>`. Does **not** implement `IAuditableCommand`. |
| 7 | `Todo.Application/Todos/AddTodoItem/AddTodoItemValidator.cs` | `public sealed class AddTodoItemValidator : AbstractValidator<AddTodoItemCommand>` — `using Core.Validation.Extensions; using FluentValidation;` | One chain: `RuleFor(x => x.Title).ValidateRequired(TodoItemApplicationErrorCodes.TodoItemTitleRequired).ValidateMaxLength(200, TodoItemApplicationErrorCodes.TodoItemTitleTooLong);` |
| 8 | `Todo.Application/Todos/AddTodoItem/AddTodoItemHandler.cs` | `public sealed class AddTodoItemHandler(ITodoItemRepository todoItemRepository) : IRequestHandler<AddTodoItemCommand, TodoItemResult>` | `Handle`: 1) `var todoItem = TodoItem.Create(request.Title);` 2) `await todoItemRepository.AddAsync(todoItem, cancellationToken).ConfigureAwait(false);` 3) `await todoItemRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);` 4) `return TodoItemResultGenerator.Generate(todoItem);` No try/catch. No `ICurrentUserService`. |
| 9 | `Todo.Application/Todos/ListTodoItems/ListTodoItemsQuery.cs` | `public sealed record ListTodoItemsQuery` — `namespace Todo.Application.Todos.ListTodoItems;` | `ListTodoItemsQuery(bool? Completed) : IRequest<List<TodoItemResult>>`. |
| 10 | `Todo.Application/Todos/ListTodoItems/ListTodoItemsQueryHandler.cs` | `public sealed class ListTodoItemsQueryHandler(ITodoItemRepository todoItemRepository) : IRequestHandler<ListTodoItemsQuery, List<TodoItemResult>>` | `Handle`: 1) `var todoItems = await todoItemRepository.GetAllAsync(cancellationToken, asNoTracking: true).ConfigureAwait(false) ?? [];` 2) `return todoItems`<br>`    .Where(x => request.Completed == null \|\| x.IsCompleted == request.Completed.Value)`<br>`    .Select(TodoItemResultGenerator.Generate)`<br>`    .ToList();` |
| 11 | `Todo.Application/Todos/GetTodoItem/GetTodoItemQuery.cs` | `public sealed record GetTodoItemQuery` — `namespace Todo.Application.Todos.GetTodoItem;` | `GetTodoItemQuery(Guid TodoItemId) : IRequest<TodoItemResult>`. |
| 12 | `Todo.Application/Todos/GetTodoItem/GetTodoItemQueryValidator.cs` | `public sealed class GetTodoItemQueryValidator : AbstractValidator<GetTodoItemQuery>` | `RuleFor(x => x.TodoItemId).ValidateRequired(TodoItemApplicationErrorCodes.TodoItemIdRequired);` |
| 13 | `Todo.Application/Todos/GetTodoItem/GetTodoItemQueryHandler.cs` | `public sealed class GetTodoItemQueryHandler(ITodoItemRepository todoItemRepository) : IRequestHandler<GetTodoItemQuery, TodoItemResult>` | `Handle`: 1) `var todoItem = await todoItemRepository.GetByIdAsync(request.TodoItemId, cancellationToken, asNoTracking: true).ConfigureAwait(false);` 2) `if (todoItem == null) { throw new NotFoundCoreException(TodoItemApplicationErrorCodes.TodoItemNotFound); }` 3) `return TodoItemResultGenerator.Generate(todoItem);` |
| 14 | `Todo.Application/Todos/CompleteTodoItem/CompleteTodoItemCommand.cs` | `public sealed record CompleteTodoItemCommand` — `namespace Todo.Application.Todos.CompleteTodoItem;` | `CompleteTodoItemCommand(Guid TodoItemId) : IRequest<TodoItemResult>`. |
| 15 | `Todo.Application/Todos/CompleteTodoItem/CompleteTodoItemValidator.cs` | `public sealed class CompleteTodoItemValidator : AbstractValidator<CompleteTodoItemCommand>` | `RuleFor(x => x.TodoItemId).ValidateRequired(TodoItemApplicationErrorCodes.TodoItemIdRequired);` |
| 16 | `Todo.Application/Todos/CompleteTodoItem/CompleteTodoItemHandler.cs` | `public sealed class CompleteTodoItemHandler(ITodoItemRepository todoItemRepository) : IRequestHandler<CompleteTodoItemCommand, TodoItemResult>` | `Handle`: 1) `var todoItem = await todoItemRepository.GetByIdAsync(request.TodoItemId, cancellationToken).ConfigureAwait(false);` (tracking) 2) `if (todoItem == null) { throw new NotFoundCoreException(TodoItemApplicationErrorCodes.TodoItemNotFound); }` 3) `todoItem.Complete();` 4) `todoItemRepository.Update(todoItem);` 5) `await todoItemRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);` 6) `return TodoItemResultGenerator.Generate(todoItem);` |
| 17 | `Todo.Application/Todos/DeleteTodoItem/DeleteTodoItemCommand.cs` | `public sealed record DeleteTodoItemCommand` — `namespace Todo.Application.Todos.DeleteTodoItem;` | `DeleteTodoItemCommand(Guid TodoItemId) : IRequest` (no result — matches `DeleteNotificationTemplateCommand`). |
| 18 | `Todo.Application/Todos/DeleteTodoItem/DeleteTodoItemValidator.cs` | `public sealed class DeleteTodoItemValidator : AbstractValidator<DeleteTodoItemCommand>` | `RuleFor(x => x.TodoItemId).ValidateRequired(TodoItemApplicationErrorCodes.TodoItemIdRequired);` |
| 19 | `Todo.Application/Todos/DeleteTodoItem/DeleteTodoItemHandler.cs` | `public sealed class DeleteTodoItemHandler(ITodoItemRepository todoItemRepository) : IRequestHandler<DeleteTodoItemCommand>` — `public async Task Handle(...)` | `Handle`: 1) `var todoItem = await todoItemRepository.GetByIdAsync(request.TodoItemId, cancellationToken).ConfigureAwait(false);` 2) `if (todoItem == null) { throw new NotFoundCoreException(TodoItemApplicationErrorCodes.TodoItemNotFound); }` 3) `todoItemRepository.Delete(todoItem);` 4) `await todoItemRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);` |

### Infrastructure

| # | Path | Type | Contract |
|---|------|------|----------|
| 20 | `Todo.Infrastructure/Todos/InMemoryTodoItemRepository.cs` | `public sealed partial class InMemoryTodoItemRepository : ITodoItemRepository` — `namespace Todo.Infrastructure.Todos;`, `using Core.DDD.Models; using System.Collections.Concurrent; using System.Linq.Expressions; using Todo.Domain.Todos;` | State + read half. Members listed below. |
| 21 | `Todo.Infrastructure/Todos/InMemoryTodoItemRepository.Writes.cs` | `public sealed partial class InMemoryTodoItemRepository` (no interface list — declared on file 20) | Write half. Members listed below. |

**File 20 — state and reads.** One permitted comment above `_todoItems` stating the hidden invariant: the store is registered as a singleton and lives for the process lifetime, so all state is lost on restart.

```
private readonly ConcurrentDictionary<Guid, TodoItem> _todoItems = new();

private static IQueryable<TodoItem> Apply(
    IQueryable<TodoItem> query,
    Func<IQueryable<TodoItem>, IQueryable<TodoItem>>? include,
    Func<IQueryable<TodoItem>, IOrderedQueryable<TodoItem>>? orderBy)
```
`Apply` returns `include` then `orderBy` applied when non-null, else `query`.

Members (exact signatures; `cancellationToken` and `asNoTracking` are accepted and ignored — there is no I/O and no change tracker):

| Signature | Body |
|-----------|------|
| `public Task<List<TodoItem>?> GetAllAsync(CancellationToken cancellationToken, Func<IQueryable<TodoItem>, IQueryable<TodoItem>>? include = null, Func<IQueryable<TodoItem>, IOrderedQueryable<TodoItem>>? orderBy = null, bool asNoTracking = false)` | `Task.FromResult<List<TodoItem>?>(Apply(_todoItems.Values.AsQueryable(), include, orderBy).ToList())` |
| `public Task<TodoItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken, Func<IQueryable<TodoItem>, IQueryable<TodoItem>>? include = null, bool asNoTracking = false)` | `Task.FromResult(Apply(_todoItems.Values.AsQueryable(), include, null).FirstOrDefault(x => x.Id == id))` |
| `public Task<List<TodoItem>> FindAsync(Expression<Func<TodoItem, bool>> predicate, CancellationToken cancellationToken, Func<IQueryable<TodoItem>, IQueryable<TodoItem>>? include = null, Func<IQueryable<TodoItem>, IOrderedQueryable<TodoItem>>? orderBy = null, bool asNoTracking = false)` | `Task.FromResult(Apply(_todoItems.Values.AsQueryable().Where(predicate), include, orderBy).ToList())` |
| `public Task<TodoItem?> FirstOrDefaultAsync(Expression<Func<TodoItem, bool>> predicate, CancellationToken cancellationToken, Func<IQueryable<TodoItem>, IQueryable<TodoItem>>? include = null, Func<IQueryable<TodoItem>, IOrderedQueryable<TodoItem>>? orderBy = null, bool asNoTracking = false)` | `Task.FromResult(Apply(_todoItems.Values.AsQueryable().Where(predicate), include, orderBy).FirstOrDefault())` |
| `public Task<PageData<TodoItem>> FindPaginatedAsync(int pageNumber, int pageSize, CancellationToken cancellationToken, Expression<Func<TodoItem, bool>>? filter = null, Func<IQueryable<TodoItem>, IQueryable<TodoItem>>? include = null, Func<IQueryable<TodoItem>, IOrderedQueryable<TodoItem>>? orderBy = null, bool asNoTracking = false)` | Apply `filter` when non-null, count into `totalItems`, `totalPages = (int)Math.Ceiling(totalItems / (double)pageSize)`, then `Apply(...)`, `Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList()`; return `new PageData<TodoItem> { Items = …, TotalItems = …, TotalPages = …, PageNumber = pageNumber, PageSize = pageSize }` wrapped in `Task.FromResult`. |
| `public Task<int> CountAsync(CancellationToken cancellationToken, Expression<Func<TodoItem, bool>>? predicate = null)` | `Task.FromResult(predicate == null ? _todoItems.Count : _todoItems.Values.AsQueryable().Count(predicate))` |

**File 21 — writes.**

| Signature | Body |
|-----------|------|
| `public Task AddAsync(TodoItem entity, CancellationToken cancellationToken)` | `_todoItems[entity.Id] = entity; return Task.CompletedTask;` |
| `public Task AddRangeAsync(List<TodoItem> entities, CancellationToken cancellationToken)` | `foreach` → `_todoItems[entity.Id] = entity;` then `Task.CompletedTask`. |
| `public void Update(TodoItem entity)` | `_todoItems[entity.Id] = entity;` |
| `public void UpdateRange(List<TodoItem> entities)` | `foreach` → `Update(entity);` |
| `public void Delete(TodoItem entity)` | `_todoItems.TryRemove(entity.Id, out _);` |
| `public void DeleteRange(List<TodoItem> entities)` | `foreach` → `Delete(entity);` |
| `public Task SaveChangesAsync(CancellationToken cancellationToken)` | `Task.CompletedTask` — writes are already durable in the dictionary. |

### API

| # | Path | Type | Contract |
|---|------|------|----------|
| 22 | `Todo.Api/Controllers/Todos/AddTodoItemRequest.cs` | `public sealed record AddTodoItemRequest(string Title);` — `namespace Todo.Api.Controllers.Todos;` | Wire contract, mapped to `AddTodoItemCommand` in the controller. |
| 23 | `Todo.Api/Controllers/Todos/TodosController.cs` | `[ApiController] [Route("api/todos")] [AllowAnonymous] public class TodosController(IMediator mediator) : ControllerBase` — `namespace Todo.Api.Controllers.Todos;` | Five actions, below. Declare `ListTodoItems` before `GetTodoItem` (repo convention). Thin: map → `mediator.Send` → result. No business logic, no try/catch. |

Actions, in declaration order:

```
[HttpGet]
public async Task<ActionResult> ListTodoItems([FromQuery] bool? completed, CancellationToken cancellationToken)
    => Ok(await mediator.Send(new ListTodoItemsQuery(completed), cancellationToken));

[HttpGet("{todoItemId:guid}")]
public async Task<ActionResult> GetTodoItem([FromRoute] Guid todoItemId, CancellationToken cancellationToken)
    => Ok(await mediator.Send(new GetTodoItemQuery(todoItemId), cancellationToken));

[HttpPost]
public async Task<ActionResult> AddTodoItem([FromBody] AddTodoItemRequest request, CancellationToken cancellationToken)
{
    var result = await mediator.Send(new AddTodoItemCommand(request.Title), cancellationToken);
    return CreatedAtAction(nameof(GetTodoItem), new { todoItemId = result.Id }, result);
}

[HttpPost("{todoItemId:guid}/complete")]
public async Task<ActionResult> CompleteTodoItem([FromRoute] Guid todoItemId, CancellationToken cancellationToken)
    => Ok(await mediator.Send(new CompleteTodoItemCommand(todoItemId), cancellationToken));

[HttpDelete("{todoItemId:guid}")]
public async Task<ActionResult> DeleteTodoItem([FromRoute] Guid todoItemId, CancellationToken cancellationToken)
{
    await mediator.Send(new DeleteTodoItemCommand(todoItemId), cancellationToken);
    return NoContent();
}
```
The action name referenced by `CreatedAtAction` **must** be exactly `GetTodoItem`; a mismatch throws `InvalidOperationException` at runtime.

### Tests

| # | Path |
|---|------|
| 24 | `Todo.Tests/Todos/Shared/TodoItemFactory.cs` |
| 25 | `Todo.Tests/Todos/TodoItemTests.cs` |
| 26 | `Todo.Tests/Todos/AddTodoItem/AddTodoItemHandlerTests.cs` |
| 27 | `Todo.Tests/Todos/AddTodoItem/AddTodoItemValidatorTests.cs` |
| 28 | `Todo.Tests/Todos/ListTodoItems/ListTodoItemsQueryHandlerTests.cs` |
| 29 | `Todo.Tests/Todos/GetTodoItem/GetTodoItemQueryHandlerTests.cs` |
| 30 | `Todo.Tests/Todos/GetTodoItem/GetTodoItemQueryValidatorTests.cs` |
| 31 | `Todo.Tests/Todos/CompleteTodoItem/CompleteTodoItemHandlerTests.cs` |
| 32 | `Todo.Tests/Todos/CompleteTodoItem/CompleteTodoItemValidatorTests.cs` |
| 33 | `Todo.Tests/Todos/DeleteTodoItem/DeleteTodoItemHandlerTests.cs` |
| 34 | `Todo.Tests/Todos/DeleteTodoItem/DeleteTodoItemValidatorTests.cs` |

`TodoItemFactory` — `public static class TodoItemFactory`, `namespace Todo.Tests.Todos.Shared;`:
```
public static TodoItem Incomplete(string title = "Write the plan") => TodoItem.Create(title);

public static TodoItem Completed(string title = "Write the plan")
{
    var todoItem = Incomplete(title);
    todoItem.Complete();
    return todoItem;
}
```
No `new TodoItem(...)`, no reflection, anywhere in the test project.

Every handler test class follows conventions §3 exactly:
```
private readonly ITodoItemRepository _todoItemRepository = Substitute.For<ITodoItemRepository>();
private readonly <Handler> _sut;

public <Handler>Tests() => ...   // constructor wires _sut only
```

## Error codes

All four live in `Todo.Application/Todos/TodoItemApplicationErrorCodes.cs`.

| Constant | Value | Thrown by | Exception type | HTTP |
|----------|-------|-----------|----------------|------|
| `TodoItemTitleRequired` | `TODO_ITEM_TITLE_REQUIRED` | `AddTodoItemValidator` via `ValidationBehaviour` | `ValidationBehaviourException` | 422 |
| `TodoItemTitleTooLong` | `TODO_ITEM_TITLE_TOO_LONG` | `AddTodoItemValidator` via `ValidationBehaviour` | `ValidationBehaviourException` | 422 |
| `TodoItemIdRequired` | `TODO_ITEM_ID_REQUIRED` | `GetTodoItemQueryValidator`, `CompleteTodoItemValidator`, `DeleteTodoItemValidator` | `ValidationBehaviourException` | 422 |
| `TodoItemNotFound` | `TODO_ITEM_NOT_FOUND` | `GetTodoItemQueryHandler`, `CompleteTodoItemHandler`, `DeleteTodoItemHandler` | `NotFoundCoreException` | 404 |

Resource strings — key **is** the code value; add all four to both files.

| Key | `Messages.en.resx` | `Messages.ar.resx` |
|-----|--------------------|--------------------|
| `TODO_ITEM_TITLE_REQUIRED` | `A todo title is required.` | `عنوان المهمة مطلوب.` |
| `TODO_ITEM_TITLE_TOO_LONG` | `A todo title must not exceed 200 characters.` | `يجب ألا يتجاوز عنوان المهمة 200 حرف.` |
| `TODO_ITEM_ID_REQUIRED` | `A todo identifier is required.` | `معرف المهمة مطلوب.` |
| `TODO_ITEM_NOT_FOUND` | `We couldn't find that todo.` | `لم نتمكن من العثور على هذه المهمة.` |

Element shape, matching the existing entries exactly:
```xml
<data name="TODO_ITEM_NOT_FOUND" xml:space="preserve">
  <value>We couldn't find that todo.</value>
</data>
```

## Domain behaviour

`TodoItem` has no `BusinessRuleViolationCoreException` guard — by Decision 13 the only state transition is idempotent, so there is no rule to violate. Exact bodies:

```csharp
public static TodoItem Create(string title)
{
    var todoItem = new TodoItem(Guid.NewGuid())
    {
        Title = title,
        IsCompleted = false,
        CreationDate = DateTimeOffset.UtcNow,
        UpdationDate = DateTimeOffset.UtcNow,
    };

    return todoItem;
}

public void Complete()
{
    if (IsCompleted)
    {
        return;
    }

    IsCompleted = true;
    UpdationDate = DateTimeOffset.UtcNow;
}
```

Invariants the implementer must preserve:
- `Create` is the only construction path; the constructor is `private`.
- A new `TodoItem` is never completed.
- `Id` comes from `Guid.NewGuid()`; nothing outside the entity assigns it.
- `CreationDate` and `UpdationDate` are set from `DateTimeOffset.UtcNow`, overriding `AuditEntity`'s `DateTimeOffset.Now` initializers.
- `Complete()` mutates `UpdationDate` **only** on the incomplete → complete transition. The already-complete path mutates nothing.
- `Title` is `init`; no handler and no other method may reassign it.
- Handlers never touch `IsCompleted` directly — only `Complete()`.

## API surface

| Method | Route | Policy | Request record | MediatR message | Success | Failures |
|--------|-------|--------|----------------|-----------------|---------|----------|
| GET | `/api/todos?completed={bool?}` | `[AllowAnonymous]` | — (`[FromQuery] bool? completed`) | `ListTodoItemsQuery` → `List<TodoItemResult>` | `200 Ok` | — |
| GET | `/api/todos/{todoItemId:guid}` | `[AllowAnonymous]` | — (`[FromRoute]`) | `GetTodoItemQuery` → `TodoItemResult` | `200 Ok` | `404` `TODO_ITEM_NOT_FOUND`; `422` `TODO_ITEM_ID_REQUIRED` |
| POST | `/api/todos` | `[AllowAnonymous]` | `AddTodoItemRequest(string Title)` | `AddTodoItemCommand` → `TodoItemResult` | `201 Created` + `Location: /api/todos/{id}` | `422` `TODO_ITEM_TITLE_REQUIRED` / `TODO_ITEM_TITLE_TOO_LONG` |
| POST | `/api/todos/{todoItemId:guid}/complete` | `[AllowAnonymous]` | — (`[FromRoute]`) | `CompleteTodoItemCommand` → `TodoItemResult` | `200 Ok` (also when already completed) | `404` `TODO_ITEM_NOT_FOUND`; `422` `TODO_ITEM_ID_REQUIRED` |
| DELETE | `/api/todos/{todoItemId:guid}` | `[AllowAnonymous]` | — (`[FromRoute]`) | `DeleteTodoItemCommand` (no result) | `204 No Content` | `404` `TODO_ITEM_NOT_FOUND`; `422` `TODO_ITEM_ID_REQUIRED` |

`TodoItemResult` JSON: `{ "id": guid, "title": string, "isCompleted": bool, "createdAt": ISO-8601 offset }`.

## Test plan

Write exactly these, and only these. Naming, `_sut`/substitute conventions, unlabelled AAA blocks, and no `.ConfigureAwait(false)` inside test method bodies, per `conventions/dotnet-testing.md`.

| # | Test class | Test method | Asserts |
|---|-----------|-------------|---------|
| 1 | `TodoItemTests` | `Create_ShouldReturnIncompleteTodoItem_WhenTitleIsProvided` | `Title` equals input; `IsCompleted` false; `Id` not `Guid.Empty` |
| 2 | `TodoItemTests` | `Create_ShouldSetCreationDate_WhenTodoItemIsCreated` | capture `var before = DateTimeOffset.UtcNow;` then `CreationDate.Should().BeOnOrAfter(before)` and `UpdationDate.Should().BeOnOrAfter(before)` |
| 3 | `TodoItemTests` | `Complete_ShouldMarkCompleted_WhenTodoItemIsIncomplete` | `IsCompleted` true; `UpdationDate.Should().BeOnOrAfter(before)` |
| 4 | `TodoItemTests` | `Complete_ShouldNotThrowOrChangeState_WhenTodoItemIsAlreadyCompleted` | build via `TodoItemFactory.Completed()`, capture `UpdationDate`, call `Complete()` again: act does not throw; `IsCompleted` still true; `UpdationDate` equals the captured value |
| 5 | `AddTodoItemValidatorTests` | `Validate_ShouldPass_WhenTitleIsValid` | `IsValid` true |
| 6 | `AddTodoItemValidatorTests` | `Validate_ShouldFail_WhenTitleIsMissing` — `[Theory]` `[InlineData(null)] [InlineData("")] [InlineData("   ")]` | `IsValid` false; `Errors` contains `x.ErrorCode == TodoItemApplicationErrorCodes.TodoItemTitleRequired` |
| 7 | `AddTodoItemValidatorTests` | `Validate_ShouldFail_WhenTitleExceedsMaxLength` | title `new string('a', 201)`; `IsValid` false; `Errors` contains `TodoItemTitleTooLong` |
| 8 | `AddTodoItemHandlerTests` | `Handle_ShouldReturnCreatedTodoItem_WhenTitleIsValid` | result `Title` equals input; `IsCompleted` false; `Id` not `Guid.Empty`; `await _todoItemRepository.Received(1).AddAsync(Arg.Any<TodoItem>(), Arg.Any<CancellationToken>())`; `Received(1).SaveChangesAsync(...)` |
| 9 | `ListTodoItemsQueryHandlerTests` | `Handle_ShouldReturnAllTodoItems_WhenCompletedFilterIsNull` | stub `GetAllAsync` with one completed + one incomplete; result count 2 |
| 10 | `ListTodoItemsQueryHandlerTests` | `Handle_ShouldReturnOnlyCompletedTodoItems_WhenCompletedIsTrue` | same stub, query `new ListTodoItemsQuery(true)`; single result; `IsCompleted` true; `Id` equals the completed entity's id |
| 11 | `ListTodoItemsQueryHandlerTests` | `Handle_ShouldReturnOnlyIncompleteTodoItems_WhenCompletedIsFalse` | same stub, `new ListTodoItemsQuery(false)`; single result; `IsCompleted` false; `Id` equals the incomplete entity's id |
| 12 | `ListTodoItemsQueryHandlerTests` | `Handle_ShouldReturnEmptyList_WhenNoTodoItemsExist` | stub returns `[]`; result `.Should().BeEmpty()` |
| 13 | `ListTodoItemsQueryHandlerTests` | `Handle_ShouldReturnEmptyList_WhenRepositoryReturnsNull` | stub returns `(List<TodoItem>?)null`; result `.Should().BeEmpty()` (covers the `?? []` branch) |
| 14 | `GetTodoItemQueryValidatorTests` | `Validate_ShouldPass_WhenTodoItemIdIsProvided` | `IsValid` true |
| 15 | `GetTodoItemQueryValidatorTests` | `Validate_ShouldFail_WhenTodoItemIdIsEmpty` | `Guid.Empty`; `IsValid` false; `Errors` contains `TodoItemIdRequired` |
| 16 | `GetTodoItemQueryHandlerTests` | `Handle_ShouldReturnTodoItem_WhenTodoItemExists` | result `Id`, `Title`, `IsCompleted`, `CreatedAt` match the entity |
| 17 | `GetTodoItemQueryHandlerTests` | `Handle_ShouldThrowNotFound_WhenTodoItemDoesNotExist` | stub `GetByIdAsync` → `(TodoItem?)null`; `await act.Should().ThrowAsync<NotFoundCoreException>().Where(x => x.ErrorCode == TodoItemApplicationErrorCodes.TodoItemNotFound)` |
| 18 | `CompleteTodoItemValidatorTests` | `Validate_ShouldPass_WhenTodoItemIdIsProvided` | `IsValid` true |
| 19 | `CompleteTodoItemValidatorTests` | `Validate_ShouldFail_WhenTodoItemIdIsEmpty` | `IsValid` false; `Errors` contains `TodoItemIdRequired` |
| 20 | `CompleteTodoItemHandlerTests` | `Handle_ShouldCompleteTodoItem_WhenTodoItemIsIncomplete` | entity `IsCompleted` true; result `IsCompleted` true; `_todoItemRepository.Received(1).Update(todoItem)`; `Received(1).SaveChangesAsync(...)` |
| 21 | `CompleteTodoItemHandlerTests` | `Handle_ShouldSucceed_WhenTodoItemIsAlreadyCompleted` | entity from `TodoItemFactory.Completed()`; act does not throw; result `IsCompleted` true; `Received(1).SaveChangesAsync(...)` |
| 22 | `CompleteTodoItemHandlerTests` | `Handle_ShouldThrowNotFound_WhenTodoItemDoesNotExist` | `ThrowAsync<NotFoundCoreException>().Where(x => x.ErrorCode == TodoItemNotFound)`; `await _todoItemRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>())` |
| 23 | `DeleteTodoItemValidatorTests` | `Validate_ShouldPass_WhenTodoItemIdIsProvided` | `IsValid` true |
| 24 | `DeleteTodoItemValidatorTests` | `Validate_ShouldFail_WhenTodoItemIdIsEmpty` | `IsValid` false; `Errors` contains `TodoItemIdRequired` |
| 25 | `DeleteTodoItemHandlerTests` | `Handle_ShouldDeleteTodoItem_WhenTodoItemExists` | `_todoItemRepository.Received(1).Delete(todoItem)`; `Received(1).SaveChangesAsync(...)` |
| 26 | `DeleteTodoItemHandlerTests` | `Handle_ShouldThrowNotFound_WhenTodoItemDoesNotExist` | `ThrowAsync<NotFoundCoreException>().Where(x => x.ErrorCode == TodoItemNotFound)`; `_todoItemRepository.DidNotReceive().Delete(Arg.Any<TodoItem>())`; `await _todoItemRepository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>())` |

Requirement → test mapping (every bullet in the request's test list is covered): create → 1, 8; invalid input → 6, 7; retrieve all → 9; filter completed → 10; filter incomplete → 11; retrieve existing → 16; retrieve non-existing → 17; complete → 3, 20; complete already-completed → 4, 21; complete non-existing → 22; delete existing → 25; delete non-existing → 26.

Do **not** write tests for `TodosController`, `InMemoryTodoItemRepository`, `TodoItemResultGenerator`, DI registration, or the MediatR pipeline (conventions §5, out of scope). Do **not** modify `Todo.Tests/Samples/SampleTests.cs`.

## Definition of done

- [ ] `dotnet build` on `Todo/Todo.slnx` succeeds with zero warnings (`TreatWarningsAsErrors=true`, `EnforceCodeStyleInBuild=true`, SonarAnalyzer active).
- [ ] `dotnet format --verify-no-changes` reports no changes.
- [ ] `dotnet test` passes; the 4 pre-existing `SampleTests` still pass and are unmodified.
- [ ] Exactly 34 new files created, at exactly the paths in **Files to create** — no others.
- [ ] Exactly 4 existing files modified, as described in **Existing code touched** — no others. `Program.cs`, `AppDbContext.cs`, and every `.csproj` are byte-identical.
- [ ] `TodoItem` lives in `Todo.Domain.Todos`, is named `TodoItem` (not `Todo`), has a private constructor and a `static Create`.
- [ ] `TodoItem` is absent from `AppDbContext`; no `DbSet`, no entity configuration, no migration, no EF reference from the todo code path.
- [ ] `ITodoItemRepository` adds no members to `IRepository<TodoItem>`.
- [ ] `InMemoryTodoItemRepository` implements all 13 `IRepository<T>` members and is registered `AddSingleton` in `AddInfrastructure`.
- [ ] Neither `InMemoryTodoItemRepository` partial file exceeds ~100 lines; no other new file exceeds ~100 lines.
- [ ] `Complete()` returns without mutating `IsCompleted` or `UpdationDate` when already completed, and sets `UpdationDate = DateTimeOffset.UtcNow` otherwise.
- [ ] No `DateTime` anywhere in the new code — `DateTimeOffset` only.
- [ ] Every `await` outside a test method body carries `.ConfigureAwait(false)`.
- [ ] File-scoped namespaces everywhere; each namespace matches its folder path.
- [ ] Commands and queries are `sealed record : IRequest<…>`; handlers and validators are `sealed class`; all use primary constructors.
- [ ] No new exception type; the only exception thrown by new code is `NotFoundCoreException`.
- [ ] No `try`/`catch` in any handler; no `ICurrentUserService` injected anywhere in the todo slice.
- [ ] All 4 error-code constants exist in `TodoItemApplicationErrorCodes` and as keys in **both** `Messages.en.resx` and `Messages.ar.resx`.
- [ ] `services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);` is present in `AddApplication`.
- [ ] `TodosController` is routed `api/todos`, is `[AllowAnonymous]`, contains no business logic, and returns 201/200/200/200/204 as specified; `CreatedAtAction` names the action `GetTodoItem`.
- [ ] All 26 tests in the **Test plan** exist, with exactly those class and method names, and no extra test methods.
- [ ] Every test entity is built through `TodoItemFactory`; no `new TodoItem(...)`, no reflection, in the test project.
- [ ] Every exception test asserts on `TodoItemApplicationErrorCodes.TodoItemNotFound`, never on a message string.
- [ ] `SaveChangesAsync` is asserted `Received(1)` on tests 8, 20, 21, 25 and `DidNotReceive()` on tests 22, 26.
- [ ] No wall-clock equality assertion; date assertions use `BeOnOrAfter(before)` with a captured `before`.
- [ ] No comments in any new file except the single hidden-invariant note above `_todoItems`.
