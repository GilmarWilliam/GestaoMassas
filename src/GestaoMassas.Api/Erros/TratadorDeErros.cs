using System.Data.Common;
using GestaoMassas.Application.Comum;
using GestaoMassas.Domain.Comum;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Api.Erros;

/// <summary>
/// Converte exceções em respostas HTTP. Só mensagens escritas para o usuário chegam a ele;
/// detalhes de erros inesperados ficam no log.
/// </summary>
public class TratadorDeErros(IProblemDetailsService problemDetailsService, ILogger<TratadorDeErros> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problema = exception switch
        {
            RegraNegocioException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Operação não permitida",
                Detail = exception.Message
            },
            RegistroAlteradoException or DbUpdateConcurrencyException => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Registro alterado",
                Detail = "Este registro foi alterado depois que você o abriu. Abra-o novamente para ver os dados atuais."
            },
            // Índice único do banco (SQLSTATE 23505): duas gravações simultâneas do mesmo dado.
            DbUpdateException { InnerException: DbException { SqlState: "23505" } } => new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Registro repetido",
                Detail = "Esses dados já foram cadastrados. Atualize a página e confira."
            },
            RegistroNaoEncontradoException => new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Registro não encontrado",
                Detail = exception.Message
            },
            _ => new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Erro inesperado",
                Detail = "Ocorreu um erro inesperado. Tente novamente em instantes."
            }
        };

        if (problema.Status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Erro inesperado em {Metodo} {Caminho}", httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = problema.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problema
        });
    }
}
