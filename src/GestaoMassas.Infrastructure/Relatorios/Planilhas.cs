using ClosedXML.Excel;
using GestaoMassas.Application.Comum;
using GestaoMassas.Application.Estoque;
using GestaoMassas.Application.Relatorios;
using GestaoMassas.Domain.Estoque;
using GestaoMassas.Domain.Pedidos;

namespace GestaoMassas.Infrastructure.Relatorios;

/// <summary>Os relatórios em Excel. Os números são os mesmos da tela.</summary>
public static class Planilhas
{
    public const string TipoDoArquivo = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const string Reais = "\"R$\" #,##0.00";
    private const string Data = "dd/mm/yyyy";
    private const string Quilos = "#,##0.0##";

    /// <summary>Uma linha por produto de cada pedido, para que ela possa filtrar e somar.</summary>
    public static byte[] Pedidos(RelatorioPedidosResponse relatorio) => Gerar(
        new Aba("Pedidos",
            [
                new("Pedido"), new("Tipo"), new("Cliente"), new("Data do pedido", Data), new("Entrega", Data),
                new("Status"), new("Produto"), new("Quantidade"), new("Entregue"), new("Cancelado"),
                new("Falta entregar"), new("Preço", Reais), new("Valor", Reais), new("Valor sem cancelados", Reais)
            ],
            relatorio.Pedidos.SelectMany(p => p.Itens.Select(i => new XLCellValue[]
            {
                p.Id, p.Tipo == TipoPedido.Balcao ? "Venda de balcão" : "Encomenda", p.ClienteNome,
                Dia(p.DataPedido), Dia(p.DataEntregaPrevista), Nome(p.Status), i.ProdutoNome, i.Quantidade,
                i.QuantidadeEntregue, i.QuantidadeCancelada, i.Saldo, i.PrecoUnitario, i.ValorTotal,
                (i.Quantidade - i.QuantidadeCancelada) * i.PrecoUnitario
            }))),
        new Aba("Totais",
            [new("Produto"), new("Quantidade"), new("Entregue"), new("Cancelado"), new("Falta entregar")],
            relatorio.Totais.Select(x => new XLCellValue[]
            {
                x.ProdutoNome, x.Quantidade, x.QuantidadeEntregue, x.QuantidadeCancelada, x.Saldo
            })));

    public static byte[] Producao(RelatorioProducaoResponse relatorio) => Gerar(
        new Aba("Produção",
            [new("Data", Data), new("Plano"), new("Produto"), new("Rolos")],
            relatorio.Producoes.SelectMany(p => p.Itens.Select(i => new XLCellValue[]
            {
                Dia(p.Data), p.PlanejamentoId is { } plano ? $"Nº {plano}" : "Fora do plano", i.ProdutoNome,
                i.Quantidade
            }))),
        new Aba("Totais",
            [new("Produto"), new("Rolos"), new("Peso (kg)", Quilos)],
            relatorio.Totais.Select(x => new XLCellValue[]
            {
                x.ProdutoNome, x.Quantidade, x.PesoGramas / 1000m
            })));

    public static byte[] Movimentacoes(RelatorioMovimentacoesResponse relatorio) => Gerar(
        new Aba("Movimentações",
            [
                new("Data", "dd/mm/yyyy hh:mm"), new("Produto"), new("O que aconteceu"), new("Motivo"),
                new("Entrada"), new("Saída"), new("Saldo")
            ],
            relatorio.Movimentacoes.Select(x => new XLCellValue[]
            {
                Calendario.NoBrasil(x.DataHora), x.ProdutoNome, Nome(x.Origem), x.Motivo,
                x.Tipo == TipoMovimentacao.Entrada ? x.Quantidade : Blank.Value,
                x.Tipo == TipoMovimentacao.Saida ? x.Quantidade : Blank.Value, x.SaldoApos
            })),
        new Aba("Totais",
            [new("Produto"), new("Entradas"), new("Saídas")],
            relatorio.Totais.Select(x => new XLCellValue[] { x.ProdutoNome, x.Entradas, x.Saidas })));

    public static byte[] Estoque(IEnumerable<SaldoResponse> saldos) => Gerar(
        new Aba("Estoque",
            [new("Produto"), new("Rolos"), new("Peso (kg)", Quilos), new("Estoque de segurança"), new("Situação")],
            saldos.Select(x => new XLCellValue[]
            {
                x.ProdutoNome, x.Quantidade, (long)x.Quantidade * x.PesoGramas / 1000m, x.EstoqueSeguranca,
                !x.ProdutoAtivo ? "Produto inativo" : x.AbaixoDaSeguranca ? "Abaixo da segurança" : "Em dia"
            })));

    private record Coluna(string Titulo, string? Formato = null);

    private record Aba(string Nome, Coluna[] Colunas, IEnumerable<XLCellValue[]> Linhas);

    private static byte[] Gerar(params Aba[] abas)
    {
        using var arquivo = new XLWorkbook();

        foreach (var aba in abas)
        {
            var planilha = arquivo.AddWorksheet(aba.Nome);

            for (var i = 0; i < aba.Colunas.Length; i++)
            {
                planilha.Cell(1, i + 1).Value = aba.Colunas[i].Titulo;
                if (aba.Colunas[i].Formato is { } formato)
                    planilha.Column(i + 1).Style.NumberFormat.Format = formato;
            }

            // Textos digitados são gravados como texto, e nunca como fórmula.
            var linha = 1;
            foreach (var valores in aba.Linhas)
            {
                linha++;
                for (var i = 0; i < valores.Length; i++)
                    planilha.Cell(linha, i + 1).Value = valores[i];
            }

            planilha.Row(1).Style.Font.Bold = true;
            planilha.SheetView.FreezeRows(1);
            planilha.Range(1, 1, linha, aba.Colunas.Length).SetAutoFilter();
            planilha.Columns().AdjustToContents(1, Math.Min(linha, 200), 8, 50);
        }

        using var memoria = new MemoryStream();
        arquivo.SaveAs(memoria);
        return memoria.ToArray();
    }

    private static DateTime Dia(DateOnly data) => data.ToDateTime(TimeOnly.MinValue);

    private static string Nome(StatusPedido status) => status switch
    {
        StatusPedido.EmProducao => "Em produção",
        StatusPedido.Pronto => "Pronto para entrega",
        _ => status.ToString()
    };

    private static string Nome(OrigemMovimentacao origem) => origem switch
    {
        OrigemMovimentacao.EstoqueInicial => "Estoque inicial",
        OrigemMovimentacao.AjustePositivo => "Ajuste: entrada",
        OrigemMovimentacao.AjusteNegativo => "Ajuste: saída",
        OrigemMovimentacao.Producao => "Produção",
        OrigemMovimentacao.EstornoProducao => "Estorno de produção",
        OrigemMovimentacao.EstornoEntrega => "Estorno de entrega",
        OrigemMovimentacao.VendaBalcao => "Venda de balcão",
        OrigemMovimentacao.EstornoVendaBalcao => "Estorno de venda de balcão",
        _ => origem.ToString()
    };
}
