using GestaoMassas.Application.Dashboard;
using Microsoft.AspNetCore.Mvc;

namespace GestaoMassas.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(DashboardService service) : ControllerBase
{
    [HttpGet]
    public Task<DashboardResponse> Obter(CancellationToken cancellationToken) =>
        service.ObterAsync(cancellationToken);
}
