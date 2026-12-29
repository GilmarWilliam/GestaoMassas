using System.Net;
using System.Net.Http.Json;
using ClosedXML.Excel;
using GestaoMassas.Application.Entregas;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Pedidos;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Application.Relatorios;
using GestaoMassas.Domain.Pedidos;
using GestaoMassas.Infrastructure.Persistencia;
using GestaoMassas.IntegrationTests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestaoMassas.IntegrationTests;

[Collection(AplicacaoCollection.Nome)]
public class RelatoriosTests(AplicacaoFixture app) : TesteDePlanejamento(app)
{
    private const string Dezembro = "de=2026-12-01&ate=2026-12-31";

    private async Task<T> ObterRelatorioAsync<T>(string rota) =>
        await LerAsync<T>(await _http.GetAsync($"/api/relatorios/{rota}"));

    private async Task<XLWorkbook> BaixarAsync(string rota)
    {
        var resposta = await _http.GetAsync($"/api/relatorios/{rota}");
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return new XLWorkbook(await resposta.Content.ReadAsStreamAsync());
    }

    private async Task<PedidoResponse> EntregarAsync(PedidoResponse pedido, int meio)
    {
        await LerAsync<EntregaResponse>(await _http.PostAsJsonAsync($"/api/pedidos/{pedido.Id}/entregas",
            new RegistrarEntregaRequest
            {
                Chave = Guid.NewGuid(), Versao = pedido.Versao, Data = Hoje,
                Itens = [new() { ProdutoId = _meio.Id, Quantidade = meio }]
            }));
        return await ObterPedidoAsync(pedido.Id);
    }

    private async Task<ProducaoResponse> ProduzirAsync(DateOnly data, int meio, int quilo, int? dia = null) =>
        await LerAsync<ProducaoResponse>(await _http.PostAsJsonAsync("/api/producoes", new RegistrarProducaoRequest
        {
            Chave = Guid.NewGuid(), Data = data, DiaId = dia, Itens = Dia(data, meio, quilo).Itens
        }, Json));

    [Fact]
    public async Task Pedidos_FiltraPorPeriodoClienteEStatus_ComTotais()
    {
        await EstoqueAsync(_meio, 100);
        var encerrado = await AcaoAsync(await EntregarAsync(await PedidoAsync(Dia28, 20, 10), 8), "encerrar");
        var aberto = await PedidoAsync(Dia5, 5);
        var cancelado = await AcaoAsync(await PedidoAsync(Dia30, 3), "cancelar");
        var venda = await LerAsync<EntregaResponse>(await _http.PostAsJsonAsync("/api/entregas/balcao",
            new VenderNoBalcaoRequest
            {
                Chave = Guid.NewGuid(), Comprador = "João",
                Itens = [new() { ProdutoId = _meio.Id, Quantidade = 2, PrecoUnitario = 7.5m }]
            }));

        var todos = await ObterRelatorioAsync<RelatorioPedidosResponse>($"pedidos?{Dezembro}");
        Assert.Equal([encerrado.Id, aberto.Id, cancelado.Id, venda.PedidoId], todos.Pedidos.Select(x => x.Id));
        Assert.Equal((395m, 145m), (todos.ValorTotal, todos.ValorEfetivo));
        Assert.Equal([(30, 10, 15, 5), (10, 0, 10, 0)], todos.Totais.Select(
            x => (x.Quantidade, x.QuantidadeEntregue, x.QuantidadeCancelada, x.Saldo)));

        Assert.Equal([venda.PedidoId, encerrado.Id, cancelado.Id], await IdsAsync($"{Dezembro}&por=Entrega"));
        Assert.Equal([aberto.Id], await IdsAsync("de=2027-01-05&ate=2027-01-05&por=Entrega"));
        Assert.Equal([venda.PedidoId], await IdsAsync($"{Dezembro}&cliente=joão"));
        Assert.Equal([encerrado.Id, cancelado.Id],
            await IdsAsync($"{Dezembro}&cliente=padaria&status=Encerrado&status=Cancelado"));

        async Task<IEnumerable<int>> IdsAsync(string filtro) =>
            (await ObterRelatorioAsync<RelatorioPedidosResponse>($"pedidos?{filtro}")).Pedidos.Select(x => x.Id);
    }

    [Fact]
    public async Task Producao_SomaCadaFormato_SemAsEstornadas()
    {
        await PedidoAsync(Dia28, 50, 39);
        var plano = await PlanejarAsync(Dia28, Dia(Hoje, 50, 39));
        await ProduzirAsync(Hoje, 50, 39, plano.Dias[0].Id);
        await ProduzirAsync(Hoje.AddDays(-1), 128, 0);
        await ProduzirAsync(new(2026, 11, 30), 0, 64);
        var errada = await ProduzirAsync(Hoje.AddDays(-2), 0, 64);
        await LerAsync<ProducaoResponse>(await _http.PostAsJsonAsync(
            $"/api/producoes/{errada.Id}/estornar", new EstornarProducaoRequest { Motivo = "Erro" }));

        var relatorio = await ObterRelatorioAsync<RelatorioProducaoResponse>($"producao?{Dezembro}");

        Assert.Equal([(Hoje.AddDays(-1), null), (Hoje, plano.Id)],
            relatorio.Producoes.Select(x => (x.Data, x.PlanejamentoId)));
        Assert.Equal([(178, 89_000L), (39, 39_000L)], relatorio.Totais.Select(x => (x.Quantidade, x.PesoGramas)));
        Assert.Equal(128_000, relatorio.PesoTotalGramas);
    }

    [Fact]
    public async Task Movimentacoes_UsamODiaDoBrasil_EFechamComOSaldo()
    {
        await EstoqueAsync(_meio, 30);
        await EstoqueAsync(_quilo, 7);
        await EntregarAsync(await PedidoAsync(Dia28, 20), 12);

        // 23h59 do dia 10 e 0h do dia 11 no Brasil.
        await using (var scope = App.Api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(
                """
                UPDATE "EstoqueMovimentacoes" SET "DataHora" =
                    CASE WHEN "Origem" = 'Entrega' THEN TIMESTAMPTZ '2026-12-11 03:00Z' ELSE TIMESTAMPTZ '2026-12-11 02:59Z' END
                """);

        var dia10 = await MovimentosAsync("de=2026-12-10&ate=2026-12-10");
        Assert.Equal([(30, 0), (7, 0)], dia10.Totais.Select(x => (x.Entradas, x.Saidas)));
        var dia11 = await MovimentosAsync("de=2026-12-11&ate=2026-12-11");
        Assert.Equal((0, 12), dia11.Totais.Select(x => (x.Entradas, x.Saidas)).Single());

        var todas = await MovimentosAsync($"{Dezembro}&produtoId={_meio.Id}");
        Assert.Equal([30, 18], todas.Movimentacoes.Select(x => x.SaldoApos));
        Assert.Equal((await SaldosAsync()).Meio, todas.Totais[0].Entradas - todas.Totais[0].Saidas);

        using var excel = await BaixarAsync($"movimentacoes/excel?{Dezembro}");
        Assert.Equal(new DateTime(2026, 12, 10, 23, 59, 0), excel.Worksheet(1).Cell("A2").GetDateTime());

        Task<RelatorioMovimentacoesResponse> MovimentosAsync(string filtro) =>
            ObterRelatorioAsync<RelatorioMovimentacoesResponse>($"movimentacoes?{filtro}");
    }

    [Fact]
    public async Task Excel_TrazOsMesmosDados_EGravaTextoComoTexto()
    {
        await _http.PutAsJsonAsync($"/api/clientes/{_cliente}", new { nome = "=1+1", ativo = true });
        await EstoqueAsync(_meio, 100);
        await SegurancaAsync(200, 0);
        var pedido = await EntregarAsync(await PedidoAsync(Dia28, 20, 10), 8);
        await ProduzirAsync(Hoje, 50, 39);

        using var pedidos = await BaixarAsync($"pedidos/excel?{Dezembro}");
        var aba = pedidos.Worksheet("Pedidos");
        Assert.Equal(3, aba.LastRowUsed()!.RowNumber());
        Assert.Equal((pedido.Id, "=1+1", false), (aba.Cell("A2").GetValue<int>(), aba.Cell("C2").GetString(),
            aba.Cell("C2").HasFormula));
        Assert.Equal(new DateTime(2026, 12, 28), aba.Cell("E2").GetDateTime());
        Assert.Equal([20, 8, 0, 12], aba.Range("H2:K2").Cells().Select(x => x.GetValue<int>()));
        Assert.Equal(200m, aba.Cell("M2").GetValue<decimal>());

        using var producao = await BaixarAsync($"producao/excel?{Dezembro}");
        Assert.Equal(25m, producao.Worksheet("Totais").Cell("C2").GetValue<decimal>());

        using var estoque = await BaixarAsync("estoque/excel");
        Assert.Equal((142, "Abaixo da segurança"),
            (estoque.Worksheet(1).Cell("B2").GetValue<int>(), estoque.Worksheet(1).Cell("E2").GetString()));
    }

    [Fact]
    public async Task SemDados_AindaGeraRelatorioEPlanilha()
    {
        Assert.Empty((await ObterRelatorioAsync<RelatorioPedidosResponse>($"pedidos?{Dezembro}")).Pedidos);
        foreach (var nome in new[] { "pedidos", "producao", "movimentacoes" })
            using (var planilha = await BaixarAsync($"{nome}/excel?{Dezembro}"))
                Assert.Equal(1, planilha.Worksheet(1).LastRowUsed()!.RowNumber());
    }

    [Theory]
    [InlineData("", "Informe a data inicial")]
    [InlineData("de=2026-12-02&ate=2026-12-01", "igual ou depois da inicial")]
    [InlineData("de=2026-01-01&ate=2027-01-02", "no máximo 1 ano")]
    public async Task PeriodoInvalido_ERecusado(string filtro, string mensagem)
    {
        foreach (var nome in new[] { "pedidos", "producao", "movimentacoes", "pedidos/excel" })
        {
            var resposta = await _http.GetAsync($"/api/relatorios/{nome}?{filtro}");
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            Assert.Contains(mensagem, WebUtility.HtmlDecode(
                System.Text.RegularExpressions.Regex.Unescape(await resposta.Content.ReadAsStringAsync())));
        }
    }
}
