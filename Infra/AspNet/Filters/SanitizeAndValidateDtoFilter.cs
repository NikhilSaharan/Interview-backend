using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using FluentValidation.Results;
using InterviewBackend.Infra.Diagnostics.Errors;
using InterviewBackend.Infra.Pipeline;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewBackend.Infra.AspNet.Filters;

/// <summary>
/// Global Action Filter that automatically executes ISanitizable.Sanitize() and FluentValidation on incoming DTO arguments.
/// </summary>
public class SanitizeAndValidateDtoFilter : IAsyncActionFilter
{
    /// <summary>
    /// Executes before controller action, validating and sanitizing all DTO parameters.
    /// </summary>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var (_, argument) in context.ActionArguments)
        {
            if (argument == null)
            {
                continue;
            }

            // 1. Sanitize input strings
            if (argument is ISanitizable sanitizable)
            {
                sanitizable.Sanitize();
            }

            // 2. Resolve FluentValidator and execute validation
            var validator_type = typeof(IValidator<>).MakeGenericType(argument.GetType());
            var validator = context.HttpContext.RequestServices.GetService(validator_type) as IValidator;

            if (validator != null)
            {
                ValidationContext<object> validation_context = new(argument);
                ValidationResult validation_result = await validator.ValidateAsync(validation_context);

                if (!validation_result.IsValid)
                {
                    string error_summary = string.Join(" ", validation_result.Errors.Select(e => e.ErrorMessage));
                    var failure_details = validation_result.Errors.Select(e => new
                    {
                        property = e.PropertyName,
                        message = e.ErrorMessage
                    }).ToList();

                    throw new NijexBadRequestException(error_summary, failure_details);
                }
            }
        }

        await next();
    }
}
