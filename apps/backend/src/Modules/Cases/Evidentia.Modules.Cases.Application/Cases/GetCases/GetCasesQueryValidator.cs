using Evidentia.Common.Domain;
using FluentValidation;

namespace Evidentia.Modules.Cases.Application.Cases.GetCases;

internal sealed class GetCasesQueryValidator : AbstractValidator<GetCasesQuery>
{
    public const int MaxPageSize = 100;

    public GetCasesQueryValidator()
    {
        RuleFor(q => q.Page)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode(ValidationCodes.MustBeGreaterThanOrEqualTo)
            .WithState(_ => new { field = "page", min = 1 });

        RuleFor(q => q.PageSize)
            .InclusiveBetween(1, MaxPageSize)
            .WithErrorCode(ValidationCodes.MustBeBetween)
            .WithState(_ => new { field = "page_size", min = 1, max = MaxPageSize });
    }
}
