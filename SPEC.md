# White.Cqrs — Technical Specification

## 1. Technical Constraints & Principles

* **Target Framework:** `net8.0`
* **Compiler Settings:** `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
* **Dependencies:**
  * `White.Functional` (`1.0.0`)
  * `White.Domain` (`1.0.0`)
  * `Microsoft.Extensions.DependencyInjection.Abstractions` (`8.0.0`)
* **Zero `dynamic`, Minimal Reflection:**
  * `SendAsync<TCommand>` (no return value) uses direct DI resolution with zero reflection.
  * `SendAsync<TResponse>`, `QueryAsync<TResponse>`, and `PublishAsync` use `ConcurrentDictionary<Type, ...>` to cache strongly-typed handler wrappers once per concrete request/event type.
* **Sequential Pipeline & Pub-Sub:**
  * `IPipelineBehavior<TRequest, TResponse>` instances execute sequentially in DI registration order (`Behavior1 -> Behavior2 -> Handler`).
  * `PublishAsync` executes `IDomainEventHandler<TEvent>` instances sequentially (`foreach` + `await`) in DI registration order to remain safe with EF Core `DbContext`. Zero handlers is a valid no-op.

---

## 2. Step 0 — PowerShell Project Scaffolding

Futtasd az alábbi parancsokat a projektváz létrehozásához:

```powershell
# 1. Gyökérmappa és git inicializálás
mkdir White.Cqrs
cd White.Cqrs
git init
dotnet new gitignore

# 2. Solution és projektek létrehozása (net8.0)
dotnet new sln -n White.Cqrs
dotnet new classlib -n White.Cqrs -f net8.0 -o src/White.Cqrs
dotnet new xunit -n White.Cqrs.Tests -f net8.0 -o tests/White.Cqrs.Tests

# 3. Projektek hozzáadása a solutionhöz és referencia bekötése
dotnet sln add src/White.Cqrs/White.Cqrs.csproj
dotnet sln add tests/White.Cqrs.Tests/White.Cqrs.Tests.csproj
dotnet add tests/White.Cqrs.Tests/White.Cqrs.Tests.csproj reference src/White.Cqrs/White.Cqrs.csproj

# 4. NuGet függőségek telepítése
dotnet add src/White.Cqrs/White.Cqrs.csproj package White.Functional --version 1.0.0
dotnet add src/White.Cqrs/White.Cqrs.csproj package White.Domain --version 1.0.0
dotnet add src/White.Cqrs/White.Cqrs.csproj package Microsoft.Extensions.DependencyInjection.Abstractions --version 8.0.0
dotnet add tests/White.Cqrs.Tests/White.Cqrs.Tests.csproj package Microsoft.Extensions.DependencyInjection --version 8.0.0

# 5. Alapértelmezett sablonfájlok törlése és alapfájlok előkészítése
Remove-Item src/White.Cqrs/Class1.cs
Remove-Item tests/White.Cqrs.Tests/UnitTest1.cs
"# White.Cqrs" | Out-File -Encoding utf8 README.md
mkdir .github/workflows -Force

# 6. Ellenőrzés
dotnet test
```

---

## 3. Project Structure

```text
White.Cqrs.sln
├── src/
│   └── White.Cqrs/
│       ├── White.Cqrs.csproj
│       ├── Contracts.cs
│       ├── IPipelineBehavior.cs
│       ├── IDispatcher.cs
│       ├── Dispatcher.cs
│       └── ServiceCollectionExtensions.cs
└── tests/
    └── White.Cqrs.Tests/
        ├── White.Cqrs.Tests.csproj   (xUnit + Microsoft.Extensions.DependencyInjection)
        ├── DispatcherTests.cs
        ├── PipelineBehaviorTests.cs
        ├── DomainEventPublishTests.cs
        └── ServiceCollectionExtensionsTests.cs
```

---

## 4. Public API Specification

### A) `Contracts.cs`

```csharp
using White.Domain;
using White.Functional;

namespace White.Cqrs;

public interface IRequest<TResponse>;

public interface ICommand : IRequest<Result>;

public interface ICommand<TResponse> : IRequest<Result<TResponse>>;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface ICommandHandler<in TCommand>
    where TCommand : ICommand
{
    Task<Result> HandleAsync(TCommand command, CancellationToken ct = default);
}

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken ct = default);
}

public interface IQueryHandler<in TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken ct = default);
}

public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct = default);
}
```

### B) `IPipelineBehavior.cs`

```csharp
namespace White.Cqrs;

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> HandleAsync(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct = default);
}
```

### C) `IDispatcher.cs`

```csharp
using White.Domain;
using White.Functional;

namespace White.Cqrs;

public interface IDispatcher
{
    Task<Result> SendAsync<TCommand>(TCommand command, CancellationToken ct = default)
        where TCommand : ICommand;

    Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken ct = default);

    Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken ct = default);

    Task PublishAsync(IDomainEvent domainEvent, CancellationToken ct = default);
}
```

### D) `Dispatcher.cs` (Implementation Details)

* Sealed class `Dispatcher(IServiceProvider serviceProvider) : IDispatcher`.
* Null checks via `ArgumentNullException.ThrowIfNull(...)` on all public methods.
* **Pipeline execution:** Resolve `IEnumerable<IPipelineBehavior<TRequest, TResponse>>`. Build the delegate chain by iterating in reverse so the first registered behavior executes outermost (`Behavior1 -> Behavior2 -> Handler`).
* **Cached wrappers (static `ConcurrentDictionary<Type, ...>`):**
  * `SendAsync<TResponse>(ICommand<TResponse> command, CancellationToken ct)` caches an internal `CommandHandlerWrapper<TResponse>` per concrete `command.GetType()`.
  * `QueryAsync<TResponse>(IQuery<TResponse> query, CancellationToken ct)` caches an internal `QueryHandlerWrapper<TResponse>` per concrete `query.GetType()`.
  * `PublishAsync(IDomainEvent domainEvent, CancellationToken ct)` caches an internal `DomainEventHandlerWrapper` per concrete `domainEvent.GetType()`, resolves `IEnumerable<IDomainEventHandler<TEvent>>`, and awaits each handler sequentially in registration order.

### E) `ServiceCollectionExtensions.cs`

```csharp
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace White.Cqrs;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWhiteCqrs(
        this IServiceCollection services,
        params Assembly[] assemblies);
}
```

* Registers `IDispatcher` -> `Dispatcher` with `Scoped` lifetime.
* Scans all provided `assemblies` for concrete, non-abstract, non-open-generic classes implementing:
  * `ICommandHandler<>`
  * `ICommandHandler<,>`
  * `IQueryHandler<,>`
  * `IDomainEventHandler<>`
* Registers each matching interface-implementation pair with `Scoped` lifetime.

---

## 5. NuGet Metadata (`src/White.Cqrs/White.Cqrs.csproj`)

* `PackageId`: `White.Cqrs`
* `Authors`: `Tamas Feher`
* `Description`: `Lightweight CQRS dispatcher, pipeline behaviors, and sequential domain event pub-sub for modern .NET.`
* `PackageLicenseExpression`: `MIT`
* `PackageReadmeFile`: `README.md`
* `RepositoryUrl`: `https://github.com/feher-tamas/White.Cqrs`
* `IncludeSymbols`: `true`, `SymbolPackageFormat`: `snupkg`

---

## 6. Implementation Steps (Aider Prompts)

Indítsd az Aidert a `White.Cqrs` repó gyökeréből:

```powershell
aider --read SPEC.md
```

### Step 1 — Contracts, Pipeline Interface & Dispatcher

> Implementáld a `SPEC.md` alapján a `Contracts.cs`, `IPipelineBehavior.cs`, `IDispatcher.cs` és `Dispatcher.cs` fájlokat a `src/White.Cqrs` projektben (állítsd be a `TreatWarningsAsErrors` és a NuGet metaadatokat is a `.csproj`-ban). Írd meg a `DispatcherTests.cs` xUnit teszteket:
>
> * `SendAsync(ICommand)` sikeres és `Result.Failure` ága
> * `SendAsync<TResponse>(ICommand<TResponse>)` sikeres és `Result<T>.Failure` ága
> * `QueryAsync<TResponse>(IQuery<TResponse>)` sikeres és `Error.NotFound` ága
> * `CancellationToken` továbbítása a handlerig
> * `null` argumentum -> `ArgumentNullException`, hiányzó handler -> `InvalidOperationException` Futtasd a `dotnet test` parancsot, és csak akkor állj meg, ha minden teszt zöld és nincs figyelmeztetés.

### Step 2 — Pipeline Behaviors & Sequential Pub-Sub Tests

> Írd meg a `PipelineBehaviorTests.cs` és `DomainEventPublishTests.cs` xUnit teszteket:
>
> * Több `IPipelineBehavior` regisztrációs sorrendű futása (kívülről befelé, majd visszafelé) `ICommand`, `ICommand<TResponse>` és `IQuery<TResponse>` esetén is
> * Short-circuit: ha egy behavior `next()` hívása nélkül `Error.Validation`-t ad vissza, a handler nem fut le
> * `PublishAsync`: 0 handler esetén hiba nélkül lefut; több `IDomainEventHandler<TEvent>` esetén szekvenciálisan, a DI regisztráció sorrendjében futnak le, és továbbítják a `CancellationToken`-t Futtasd a `dotnet test` parancsot.

### Step 3 — DI Registration (`AddWhiteCqrs`)

> Implementáld a `ServiceCollectionExtensions.cs` fájlt (`AddWhiteCqrs`) és a `ServiceCollectionExtensionsTests.cs` teszteket:
>
> * `IDispatcher` feloldható `Scoped` életciklussal
> * Assembly-szkennelés beregisztrálja a teszt assembly-ben lévő `ICommandHandler<>`, `ICommandHandler<,>`, `IQueryHandler<,>` és `IDomainEventHandler<>` implementációkat
> * Absztrakt és nyitott generikus osztályokat figyelmen kívül hagyja Futtasd a `dotnet test` parancsot.