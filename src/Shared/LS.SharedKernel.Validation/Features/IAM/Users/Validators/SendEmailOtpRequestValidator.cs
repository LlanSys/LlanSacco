using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.Domain.Features.IAM.Users.Enums;
using LS.SharedKernel.Validation.Validators.Common;
using FluentValidation;
using System;

namespace LS.SharedKernel.Validation.Features.IAM.Users.Validators;

public sealed class SendEmailOtpRequestValidator : Validator<SendEmailOtpRequest>
{
    public SendEmailOtpRequestValidator()
    {
        RuleFor(request => request.UserId).NotEmpty().MaximumLength(450);
        RuleFor(request => request.Purpose)
            .NotEmpty()
            .Must(BeKnownOtpPurpose)
            .WithMessage("OTP purpose is not supported.");

        RuleFor(request => request.ChallengeToken).MaximumLength(4096);
    }

    private static bool BeKnownOtpPurpose(string purpose)
        => Enum.TryParse<OtpPurpose>(purpose, ignoreCase: true, out _);
}
