# CommunityToolkit.Mvvm Guidelines for Coding Agents

This project uses `CommunityToolkit.Mvvm` as the default MVVM toolkit. Before editing ViewModels, commands, validation, or view-model messaging, follow this guide and match the style already present in the repository.

## Default stance

Use the toolkit to remove MVVM boilerplate, not to hide application behavior. ViewModels should stay small, testable, and UI-framework-agnostic. Prefer generated observable properties and generated commands, but keep business rules explicit and easy to test.

Use `CommunityToolkit.Mvvm`, not the older `Microsoft.Toolkit.Mvvm` namespace/package name.

```xml
<PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2" />
```

If the repo uses central package management, update the central version file instead of individual `.csproj` files. Do not upgrade the package casually; run the test suite and check generated-code/analyzer warnings after any upgrade.

Typical namespaces:

```csharp
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.Mvvm.Messaging.Messages;
```

## ViewModel shape

Use `partial` ViewModel classes when using source generators.

```csharp
public partial class CustomerDetailsViewModel : ObservableObject
{
    private readonly ICustomerService customerService;

    public CustomerDetailsViewModel(ICustomerService customerService)
    {
        this.customerService = customerService;
    }
}
```

Pick the base class deliberately:

| Need | Use |
| --- | --- |
| Property change notifications | `ObservableObject` |
| Validation with `INotifyDataErrorInfo` | `ObservableValidator` |
| Messenger-aware activation/deactivation | `ObservableRecipient` |

Do not derive domain entities from toolkit base classes unless the entity is intentionally UI-bindable. If a persistence model needs binding, prefer a ViewModel/wrapper over contaminating the domain model.

## Observable properties

Prefer source-generated properties over manual `SetProperty` boilerplate.

Field-backed style is the safest default and works broadly:

```csharp
public partial class CustomerDetailsViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayName))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private Customer? selectedCustomer;

    public string DisplayName => SelectedCustomer?.Name ?? "No customer selected";

    private bool CanSave() => SelectedCustomer is not null;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private Task SaveAsync() => customerService.SaveAsync(SelectedCustomer!);
}
```

Use partial-property syntax only if this repository is already configured for it, or if the toolchain/analyzers explicitly require it, such as WinUI/UWP Native AOT scenarios. Toolkit 8.4 introduced partial-property support and recommends it in some cases, but it may require a newer SDK/Visual Studio and language-version configuration. Do not mix styles inside a single ViewModel without a good reason.

Never assign generated backing fields directly from outside generator hooks. Set the public generated property instead so `PropertyChanged`, dependent-property notifications, validation, and command invalidation all run.

Good:

```csharp
SelectedCustomer = customer;
```

Bad:

```csharp
selectedCustomer = customer;
```

Use generated change hooks for side effects around one property change:

```csharp
[ObservableProperty]
private string? searchText;

partial void OnSearchTextChanged(string? value)
{
    SearchCommand.NotifyCanExecuteChanged();
}
```

Prefer `[NotifyCanExecuteChangedFor]` and `[NotifyPropertyChangedFor]` when the dependency is static and obvious. Use partial hooks when the logic is conditional or affects services, child objects, subscriptions, or async orchestration.

Avoid heavy work in property getters. Computed properties should be cheap; expensive operations belong in services or commands.

## Commands

Prefer `[RelayCommand]` on private methods instead of manually exposing `ICommand` properties.

```csharp
[RelayCommand]
private void Clear()
{
    SearchText = null;
}

[RelayCommand(CanExecute = nameof(CanRefresh))]
private async Task RefreshAsync(CancellationToken cancellationToken)
{
    IsBusy = true;

    try
    {
        Customers = await customerService.GetCustomersAsync(cancellationToken);
    }
    finally
    {
        IsBusy = false;
    }
}

private bool CanRefresh() => !IsBusy;
```

Generated names matter. `RefreshAsync` becomes `RefreshCommand`; `Clear` becomes `ClearCommand`. Bind to those generated command properties.

For async commands:

- Return `Task`, never `async void`.
- Accept a `CancellationToken` when cancellation is meaningful.
- Keep the default non-concurrent behavior unless the user can safely run the operation multiple times.
- Use `IncludeCancelCommand = true` for long-running operations that the UI should cancel.
- Handle expected errors inside the command and expose user-visible state through properties. Do not rely on swallowed exceptions.

Example:

```csharp
[RelayCommand(IncludeCancelCommand = true)]
private async Task ImportAsync(CancellationToken cancellationToken)
{
    ErrorMessage = null;

    try
    {
        await importService.ImportAsync(cancellationToken);
    }
    catch (OperationCanceledException)
    {
        // Cancellation is not an error.
    }
    catch (Exception ex)
    {
        ErrorMessage = ex.Message;
    }
}
```

If a command's `CanExecute` depends on a property, wire the dependency with `[NotifyCanExecuteChangedFor(nameof(TheCommand))]`. The command will not magically know its `CanExecute` result changed.

## Validation

Use `ObservableValidator` for editable forms that need validation state in the UI.

```csharp
public partial class RegistrationViewModel : ObservableValidator
{
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required]
    [MinLength(2)]
    private string? name;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        ValidateAllProperties();

        if (HasErrors)
        {
            return;
        }

        await registrationService.SubmitAsync(Name!);
    }

    private bool CanSubmit() => !HasErrors;
}
```

Use standard `System.ComponentModel.DataAnnotations` attributes first. Reach for custom validation attributes or `ValidateProperty(...)` when validation depends on another property or a service. After manual validation changes, refresh related command state.

## Messaging

Use `IMessenger` only for decoupled cross-component notifications. Do not use it as a substitute for direct constructor-injected services, command parameters, or normal method calls.

Prefer injecting `IMessenger` into ViewModels that need it, especially in tests. Avoid reaching for `WeakReferenceMessenger.Default` from arbitrary code unless the repo already follows that pattern.

Message types should be small and specific:

```csharp
public sealed class CustomerSavedMessage : ValueChangedMessage<Customer>
{
    public CustomerSavedMessage(Customer value) : base(value)
    {
    }
}
```

For recipient ViewModels, prefer `ObservableRecipient` and register while active:

```csharp
public sealed partial class CustomerListViewModel
    : ObservableRecipient, IRecipient<CustomerSavedMessage>
{
    public CustomerListViewModel(IMessenger messenger) : base(messenger)
    {
    }

    public void Receive(CustomerSavedMessage message)
    {
        // Update local state from message.Value.
    }
}
```

Set `IsActive` from the view lifecycle where appropriate. `ObservableRecipient` automatically unregisters on deactivation, which avoids stale handlers and leaks. If using `StrongReferenceMessenger`, manual unregistering is mandatory when recipients are no longer needed.

## Dependency injection

Prefer constructor injection. Services used by ViewModels should be interfaces, and platform-specific APIs should be hidden behind those interfaces.

Good:

```csharp
public OrdersViewModel(IOrdersService ordersService, IMessenger messenger)
{
    this.ordersService = ordersService;
    this.messenger = messenger;
}
```

Avoid service-location from inside ViewModels unless maintaining legacy code. If `Ioc.Default` appears in the repo, treat it as an existing convention, not as a reason to introduce more global resolution.

## Views and bindings

Keep view code responsible for presentation and lifecycle. Keep ViewModels responsible for state and user-intent handling. Do not put `Page`, `Window`, `Button`, `Dispatcher`, or navigation framework types into ViewModels unless this repo already has a deliberate abstraction for them.

Bind to generated properties and commands. Do not bind to fields. For command parameters, use strongly typed command methods when possible:

```csharp
[RelayCommand]
private void SelectCustomer(Customer customer)
{
    SelectedCustomer = customer;
}
```

## Generated-code hygiene

When a generator warning appears, fix the source declaration rather than editing generated files. Generated files are build output and must not be committed unless the repo has an explicit policy to commit them.

Common fixes:

| Symptom | Likely fix |
| --- | --- |
| Generator cannot create property/command | Make the containing class, and nested containing types, `partial` |
| Command button does not enable/disable | Add `[NotifyCanExecuteChangedFor]` or call `NotifyCanExecuteChanged()` |
| Dependent computed property does not refresh | Add `[NotifyPropertyChangedFor]` |
| Validation attributes do nothing | Use `ObservableValidator` plus `[NotifyDataErrorInfo]` |
| Messenger recipient keeps firing | Unregister or use `ObservableRecipient` activation/deactivation |

## Testing expectations

Every non-trivial ViewModel change should be testable without UI automation. Prefer tests that instantiate the ViewModel with fake services and assert:

- property values and dependent property notifications,
- command `CanExecute` behavior before and after state changes,
- async command success, cancellation, and expected failure behavior,
- validation errors from `ObservableValidator`,
- messenger send/receive behavior using an isolated `WeakReferenceMessenger` instance.

## Review checklist

Before submitting code, verify:

- ViewModel classes using generators are `partial`.
- Generated properties are assigned through public properties, not backing fields.
- `CanExecute` dependencies are invalidated.
- Async commands return `Task`, handle expected failures, and support cancellation where useful.
- ViewModels do not reference UI controls or concrete platform APIs.
- Messenger usage is justified and recipients are unregistered or lifecycle-managed.
- New services are injected, not resolved globally.
- Tests cover changed ViewModel behavior.
