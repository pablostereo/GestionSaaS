using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace GestionSaaS.Api.Infraestructura;

/// <summary>
/// Evita que MVC lea el formulario multipart antes de entrar a la acción.
/// Así la acción lo lee ella misma y puede responder un mensaje propio si el archivo es demasiado grande.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public class SinLecturaAutomaticaDeFormularioAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
