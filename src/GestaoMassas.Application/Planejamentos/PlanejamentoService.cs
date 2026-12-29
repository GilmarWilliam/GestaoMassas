using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Producoes;
using GestaoMassas.Domain.Calculos;
using GestaoMassas.Domain.Comum;
using GestaoMassas.Domain.Planejamentos;
using GestaoMassas.Domain.Producoes;
using Microsoft.EntityFrameworkCore;

namespace GestaoMassas.Application.Planejamentos;

/// <summary>Confirma e altera planos. Toda operação relê os dados com a trava operacional.</summary>
public class PlanejamentoService(
    IAppDbContext db, OperacaoUnica operacaoUnica, Calendario calendario, ConsultaDePlanejamentos consulta)
{
    public async Task<PlanejamentoResponse> ConfirmarAsync(
        ConfirmarPlanejamentoRequest dados, int usuarioId, CancellationToken cancellationToken)
    {
        var id = await operacaoUnica.ExecutarAsync(
            "ConfirmacaoDePlanejamento", dados.Chave!.Value, dados, usuarioId, async () =>
            {
                var hoje = calendario.Hoje;
                var (periodo, dias) = await PrepararAsync(dados, dados.DataLimite, null, hoje, cancellationToken);
                var pedidos = periodo.PedidosDescobertos;
                var plano = new Planejamento(periodo.DataLimite, periodo.CapacidadeDiaGramas, dados.Observacao,
                    periodo.Necessidades, dias, pedidos, hoje, usuarioId);

                db.Planejamentos.Add(plano);
                await MarcarEmProducaoAsync(pedidos, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                return plano.Id;
            }, cancellationToken);

        return await consulta.ObterAsync(id, cancellationToken);
    }

    public Task<PlanejamentoResponse> AjustarAsync(
        int id, AjustarPlanejamentoRequest dados, CancellationToken cancellationToken) =>
        AlterarAsync(id, dados.Versao!.Value, async plano =>
        {
            var hoje = calendario.Hoje;
            var (periodo, dias) = await PrepararAsync(dados, null, id, hoje, cancellationToken);
            var pedidos = periodo.PedidosDescobertos;

            plano.Ajustar(dados.Observacao, periodo.Necessidades, dias, pedidos,
                await db.ProduzidoAsync(plano, cancellationToken), hoje);
            await MarcarEmProducaoAsync(pedidos, cancellationToken);
        }, cancellationToken);

    public Task<PlanejamentoResponse> ReagendarAsync(
        int id, int diaId, ReagendarRequest dados, CancellationToken cancellationToken) =>
        AlterarAsync(id, dados.Versao!.Value, async plano =>
        {
            await ExigirDatasLivresAsync([dados.NovaData!.Value], id, cancellationToken);
            plano.Reagendar(diaId, dados.NovaData.Value, calendario.Hoje);
        }, cancellationToken);

    public Task<PlanejamentoResponse> DispensarAsync(
        int id, int diaId, int versao, CancellationToken cancellationToken) =>
        AlterarAsync(id, versao, plano =>
        {
            plano.Dispensar(diaId);
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<PlanejamentoResponse> CancelarAsync(int id, int versao, CancellationToken cancellationToken) =>
        AlterarAsync(id, versao, plano =>
        {
            plano.Cancelar();
            return Task.CompletedTask;
        }, cancellationToken);

    private async Task<PlanejamentoResponse> AlterarAsync(
        int id, int versao, Func<Planejamento, Task> alterar, CancellationToken cancellationToken)
    {
        await db.ExecutarComTravaAsync(async () =>
        {
            var plano = await CarregarAsync(id, cancellationToken)
                ?? throw new RegistroNaoEncontradoException("Planejamento não encontrado.");

            if (plano.Versao != versao)
                throw new RegistroAlteradoException();

            await alterar(plano);
            await db.SaveChangesAsync(cancellationToken);
            await LiberarPedidosAsync(plano, cancellationToken);
            return id;
        }, cancellationToken);

        return await consulta.ObterAsync(id, cancellationToken);
    }

    internal Task<Planejamento?> CarregarAsync(int id, CancellationToken cancellationToken) =>
        db.Planejamentos
            .Include(x => x.Dias).ThenInclude(x => x.Itens).Include(x => x.Itens).Include(x => x.Pedidos)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    /// <summary>Recalcula a necessidade com os dados atuais e confere se ainda é a que a pessoa viu.</summary>
    private async Task<(CalculoDoPeriodo Periodo, List<DiaProposto> Dias)> PrepararAsync(
        SalvarPlanejamentoRequest dados, DateOnly? dataLimite, int? planejamentoId, DateOnly hoje,
        CancellationToken cancellationToken)
    {
        var cenario = await Cenario.CarregarAsync(db, hoje, cancellationToken);
        var periodo = cenario.CalcularPeriodo(dataLimite, planejamentoId);
        var conferida = dados.NecessidadeConferida
            .GroupBy(x => x.ProdutoId!.Value).ToDictionary(x => x.Key, x => x.Sum(i => i.Quantidade!.Value));

        if (periodo.Necessidades.Exists(x => x.Obrigatoria != conferida.GetValueOrDefault(x.Produto.ProdutoId)))
            throw new RegraNegocioException(
                "Os pedidos ou o estoque mudaram desde o cálculo. Calcule de novo para ver os números atuais.");

        var dias = ConsultaDePlanejamentos.ParaDias(dados.Dias);
        await ExigirDatasLivresAsync(dias.ConvertAll(x => x.Data), planejamentoId, cancellationToken);
        return (periodo, dias);
    }

    /// <summary>Uma data livre não tem produção registrada nem prevista em outro plano.</summary>
    internal async Task ExigirDatasLivresAsync(
        List<DateOnly> datas, int? planejamentoId, CancellationToken cancellationToken)
    {
        var ocupada = await db.Planejamentos.Where(x => x.Id != planejamentoId)
            .SelectMany(x => x.Dias)
            .Where(x => x.Status == StatusPlanejamentoDia.Previsto && datas.Contains(x.DataPrevista))
            .OrderBy(x => x.DataPrevista).Select(x => (DateOnly?)x.DataPrevista)
            .FirstOrDefaultAsync(cancellationToken);

        if (ocupada is not null)
            throw new RegraNegocioException(
                $"Já existe produção planejada para {ocupada:dd/MM/yyyy}. Escolha outra data.");

        var produzida = await db.Producoes
            .Where(x => x.Status == StatusProducao.Confirmada && datas.Contains(x.DataProducao))
            .Select(x => (DateOnly?)x.DataProducao).FirstOrDefaultAsync(cancellationToken);

        if (produzida is not null)
            throw new RegraNegocioException(
                $"Já existe produção registrada em {produzida:dd/MM/yyyy}. Escolha outra data.");
    }

    internal async Task MarcarEmProducaoAsync(HashSet<int> pedidos, CancellationToken cancellationToken) =>
        (await db.Pedidos.Where(x => pedidos.Contains(x.Id)).ToListAsync(cancellationToken))
            .ForEach(x => x.EntrarEmProducao());

    /// <summary>
    /// Quando o plano termina, os pedidos que não estão em outro plano em aberto voltam a Confirmado e seguem
    /// gerando demanda. Se algo foi produzido, os que o estoque já atende continuam Em produção até ela
    /// marcar que estão prontos.
    /// </summary>
    internal async Task LiberarPedidosAsync(Planejamento plano, CancellationToken cancellationToken)
    {
        if (plano.Status == StatusPlanejamento.Confirmado)
            return;

        var atendidos = plano.Status == StatusPlanejamento.Cancelado
            ? []
            : (await Cenario.CarregarAsync(db, calendario.Hoje, cancellationToken)).CoberturaGeral().Itens
                .GroupBy(x => x.PedidoId)
                .Where(x => x.All(i => i.Situacao == SituacaoDaCobertura.CobertoPeloEstoque))
                .Select(x => x.Key).ToHashSet();
        var ids = plano.Pedidos.Select(x => x.PedidoId).Except(atendidos).ToList();
        var emOutroPlano = db.Planejamentos
            .Where(x => x.Id != plano.Id && x.Status == StatusPlanejamento.Confirmado)
            .SelectMany(x => x.Pedidos).Select(x => x.PedidoId);

        (await db.Pedidos.Where(x => ids.Contains(x.Id) && !emOutroPlano.Contains(x.Id)).ToListAsync(cancellationToken))
            .ForEach(x => x.SairDaProducao());
        await db.SaveChangesAsync(cancellationToken);
    }
}
