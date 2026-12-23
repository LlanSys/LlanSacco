using System;
using System.Collections.Generic;
using System.Text;

namespace LS.SharedKernel.Dtos.Utilities;

public static class ErrorCodes
{
    public const string Validation = "VALIDATION_ERROR";
    public const string Forbidden = "FORBIDDEN";
    public const string BusinessRule = "BUSINESS_RULE";
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";
    public const string Unexpected = "UNEXPECTED_ERROR";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string Unauthorized = "UNAUTHORIZED";

    /// <summary>The provider may have started the payment, but its answer never came.</summary>
    public const string PaymentUnconfirmed = "PAYMENT_UNCONFIRMED";
}
