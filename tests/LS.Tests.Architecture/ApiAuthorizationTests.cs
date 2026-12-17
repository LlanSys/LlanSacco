using LS.Api.Common.Authorization;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using System.Reflection;

namespace LS.Tests.Architecture;

public sealed class ApiAuthorizationTests
{
    private static readonly string[] ControllersAllowedWithoutPermissionRequirement =
    [
        "AuthController",
        // Microsoft and Google sign-in, invitation acceptance and Connect: authentication flows like AuthController.
        // Connect requires a signed-in session plus a password confirmation; the rest run before sign-in.
        "ExternalSignInController",
        "TotpController"
    ];

    private static readonly string[] ActionsAllowedWithoutPermissionRequirement =
    [
        "IamAdminController.GetNavigationMenus",
        "PaymentsController.StripeWebhook",
        "PaymentsController.MpesaStkCallback",
        "PaymentsController.MpesaC2BValidation",
        "PaymentsController.MpesaC2BConfirmation",
        "ProfileController.GetProfilePicture",
        "ProfileController.UpdateProfilePicture",
        // Runs before sign-in: tells a UI which workspace its address belongs to; the tenant is already validated.
        "WorkspacesController.Resolve",
        "StampProvisioningController.Complete" // Dedicated GitHub OIDC policy; IAM bearer permissions cannot authenticate this endpoint.
    ];

    private static readonly string[] MemberOwnedActions =
    [
        "GuarantorsController.NominateGuarantor",
        "GuarantorsController.RespondToGuarantor",
        "LoanApplicationsController.AcceptGuarantor",
        "LoanApplicationsController.GetMyGuarantorPledges"
    ];

    private static readonly string[] AuthControllerAllowedActions =
    [
        "ForgotPassword",
        "GetCurrentUser",
        "GetOtpStatus",
        "Login",
        "Logout",
        "RefreshToken",
        "ResetPassword",
        "ValidatePasswordResetLink",
        "SendEmailOtp",
        "VerifyEmailOtp",
        "VerifyPasswordResetOtp",
        "VerifyPassword",
        "ChangePassword",
        "ExchangeSsoCode",
        "LoginWithPasskey",
        "RegisterPasskey",
        "RequestPasskeyLoginOptions",
        "RequestPasskeyRegistrationOptions",
        "GetPasskeys",
        "RemovePasskey"
    ];

    [Fact]
    public void Api_Controller_Actions_Should_Declare_Authorization_Intent()
    {
        var unsecuredActions = GetControllerActions()
            .Where(action => !HasAuthorizationIntent(action.Controller, action.Method))
            .Select(action => $"{action.Controller.Name}.{action.Method.Name}")
            .Order(StringComparer.Ordinal)
            .ToList();

        unsecuredActions.Should().BeEmpty(
            because: "every API action must explicitly declare [Authorize], [AllowAnonymous], or a permission policy. Found: {0}",
            string.Join(", ", unsecuredActions));
    }

    [Fact]
    public void Feature_Controller_Actions_Should_Use_Permission_Requirements()
    {
        var memberActions = GetControllerActions().Where(action => action.Method.IsDefined(typeof(MemberSelfServiceAttribute))).ToArray();
        Assert.Equal(
            MemberOwnedActions.Order(StringComparer.Ordinal),
            memberActions
                .Select(action => $"{action.Controller.Name}.{action.Method.Name}")
                .Order(StringComparer.Ordinal));

        Assert.All(memberActions, action => Assert.False(HasAttribute<AllowAnonymousAttribute>(action.Controller, action.Method)));

        var actionsWithoutPermissions = GetControllerActions()
            .Where(action => !ControllersAllowedWithoutPermissionRequirement.Contains(action.Controller.Name, StringComparer.Ordinal))
            .Where(action => !ActionsAllowedWithoutPermissionRequirement.Contains($"{action.Controller.Name}.{action.Method.Name}", StringComparer.Ordinal))
            .Where(action => !action.Method.IsDefined(typeof(MemberSelfServiceAttribute)))
            .Where(action => !HasPermissionRequirement(action.Controller, action.Method))
            .Select(action => action.Method)
            .OrderBy(method => method.DeclaringType!.FullName + "." + method.Name, StringComparer.Ordinal)
            .ToList();

        Guardrails.ArchitectureDebt.AssertMembers("AUTH001", actionsWithoutPermissions, "Feature action lacks RequirePermission; Authorize alone is insufficient", 7);
    }

    /// <summary>
    /// A permission ties an action to its module, but member self-service needs none, so every controller of an optional
    /// module names it.
    /// </summary>
    [Fact]
    public void Controllers_Of_Optional_Modules_Should_Name_Their_Module()
    {
        (string Feature, string? Module)[] owners =
        [
            ("Accounting", "accounting"), ("Banking", "banking"), ("CheckOff", "checkoff"), ("Cutover", "cutover"), ("HR", "hr"),
            ("Loans", "loans"), ("Membership", "membership"), ("Shared.Payments", "payments"),
            ("ControlPlane", null), ("IAM", null), ("Shared.Branches", null), ("Shared.OrgSettings", null)
        ];

        var problems = new List<string>();
        foreach (var controller in GetControllerActions().Select(static action => action.Controller).Distinct())
        {
            var feature = controller.Namespace!["LS.Api.Features.".Length..] + ".";
            var owner = owners.Where(owner => feature.StartsWith(owner.Feature + ".", StringComparison.Ordinal)).ToArray();
            var module = controller.GetCustomAttribute<RequireModuleAttribute>()?.ModuleKey;

            if (owner.Length != 1 || module != owner[0].Module)
            {
                problems.Add($"{controller.FullName} names '{module}'. Add its feature to this test if it is new.");
            }
        }

        Assert.Empty(problems);
    }

    /// <summary>ASP.NET Core answers 500, not 403, when an action names a policy that nothing registers.</summary>
    [Fact]
    public void Controller_Actions_Should_Only_Name_Registered_Policies()
    {
        string[] registered = ["MemberSelfService", "StampProvisioning.Complete"];

        var unknown = GetControllerActions()
            .SelectMany(action => action.Controller.GetCustomAttributes<AuthorizeAttribute>()
                .Concat(action.Method.GetCustomAttributes<AuthorizeAttribute>())
                .Where(attribute => attribute.Policy is { } policy
                    && !policy.StartsWith("Permission:", StringComparison.OrdinalIgnoreCase)
                    && !registered.Contains(policy, StringComparer.Ordinal))
                .Select(attribute => $"{action.Controller.Name}.{action.Method.Name}: {attribute.Policy}"))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(unknown);
    }

    [Fact]
    public void StampProvisioningController_Should_Only_Accept_The_Provisioning_Workflow_Identity()
    {
        var controller = AssemblyReferences.Api.GetTypes().Single(type => type.Name == "StampProvisioningController");

        Assert.False(controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true));
        Assert.False(controller.IsDefined(typeof(RequirePermissionAttribute), inherit: true));
        Assert.Equal("StampProvisioning.Complete", controller.GetCustomAttribute<AuthorizeAttribute>()!.Policy);
        Assert.All(
            controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly),
            method => Assert.False(method.IsDefined(typeof(AllowAnonymousAttribute)) || method.IsDefined(typeof(AuthorizeAttribute))));
    }

    [Fact]
    public void AuthController_Should_Only_Expose_Authentication_Actions()
    {
        var unexpectedActions = GetControllerActions()
            .Where(static action => action.Controller.Name == "AuthController")
            .Select(static action => action.Method.Name)
            .Except(AuthControllerAllowedActions, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        unexpectedActions.Should().BeEmpty(
            because: "AuthController must stay limited to authentication/session endpoints. Admin or provisioning endpoints belong in IamAdminController. Found: {0}",
            string.Join(", ", unexpectedActions));
    }

    private static IEnumerable<(Type Controller, MethodInfo Method)> GetControllerActions()
    {
        return AssemblyReferences.Api
            .GetTypes()
            .Where(static type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .Where(static type => type.Namespace?.StartsWith("LS.Api.Features.", StringComparison.Ordinal) == true)
            .SelectMany(static controller => controller
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(HasHttpMethodAttribute)
                .Select(method => (controller, method)));
    }

    private static bool HasHttpMethodAttribute(MethodInfo method) => method.GetCustomAttributes(inherit: true).OfType<HttpMethodAttribute>().Any();

    private static bool HasAuthorizationIntent(Type controller, MethodInfo method)
    {
        return HasAttribute<AllowAnonymousAttribute>(controller, method)
            || HasAttribute<AuthorizeAttribute>(controller, method);
    }

    private static bool HasPermissionRequirement(Type controller, MethodInfo method) => HasAttribute<RequirePermissionAttribute>(controller, method);

    private static bool HasAttribute<TAttribute>(Type controller, MethodInfo method)
        where TAttribute : Attribute
    {
        return controller.GetCustomAttributes(inherit: true).OfType<TAttribute>().Any()
            || method.GetCustomAttributes(inherit: true).OfType<TAttribute>().Any();
    }
}
