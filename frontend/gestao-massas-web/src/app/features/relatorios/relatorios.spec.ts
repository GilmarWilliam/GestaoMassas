import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { DEFAULT_CURRENCY_CODE, LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { RelatorioEstoque } from './relatorio-estoque';
import { RelatorioMovimentacoes } from './relatorio-movimentacoes';
import { RelatorioPedidos } from './relatorio-pedidos';
import { RelatorioProducao } from './relatorio-producao';

registerLocaleData(localePt, 'pt-BR');

const meio = { produtoId: 1, produtoNome: 'Rolo 500 g' };
const pedidos = {
  pedidos: [
    {
      id: 5,
      clienteNome: 'Maria',
      dataPedido: '2026-12-01',
      dataEntregaPrevista: '2026-12-26',
      status: 'Encerrado',
      itens: [{ ...meio, quantidade: 20 }],
      valorTotal: 140,
    },
  ],
  totais: [{ ...meio, quantidade: 20, quantidadeEntregue: 12, quantidadeCancelada: 8, saldo: 0 }],
  valorTotal: 140,
  valorEfetivo: 84,
};

describe('Relatórios', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

  const texto = () => html.textContent!.replace(/\s+/g, ' ');

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
        { provide: DEFAULT_CURRENCY_CODE, useValue: 'BRL' },
      ],
    });
    api = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    api.verify();
    vi.restoreAllMocks();
  });

  async function abrir(componente: Type<unknown>): Promise<void> {
    tela = TestBed.createComponent(componente);
    html = tela.nativeElement;
    await tela.whenStable();
  }

  /** Espera a pausa da digitação e devolve o pedido feito à API. */
  async function consulta(nome: string) {
    await new Promise((ok) => setTimeout(ok, 350));
    return api.expectOne((r) => r.url === `/api/relatorios/${nome}`);
  }

  async function mudar(id: string, valor: string, evento = 'change'): Promise<void> {
    const campo = html.querySelector<HTMLInputElement>(`#${id}`)!;
    campo.value = valor;
    campo.dispatchEvent(new Event(evento));
    await tela.whenStable();
  }

  async function clicar(rotulo: string): Promise<void> {
    [...html.querySelectorAll('button')].find((b) => b.textContent!.includes(rotulo))!.click();
    await tela.whenStable();
  }

  it('pedidos: aplica os filtros e baixa o Excel com os mesmos', async () => {
    await abrir(RelatorioPedidos);
    const inicial = await consulta('pedidos');
    expect(inicial.request.params.get('de')).toMatch(/-01$/);
    expect(inicial.request.params.has('status')).toBe(false);
    inicial.flush(pedidos);
    await tela.whenStable();
    expect(texto()).toContain('R$ 84,00 sem o que foi cancelado (R$ 140,00 com os cancelados)');
    expect(texto()).toContain('Maria');

    await mudar('de', '2026-12-01');
    await mudar('ate', '2026-12-31');
    await mudar('por', 'Entrega');
    await mudar('status', 'Encerrado');
    await mudar('cliente', ' mar ', 'input');
    const filtrada = await consulta('pedidos');
    const esperado = 'de=2026-12-01&ate=2026-12-31&por=Entrega&status=Encerrado&cliente=mar';
    expect(filtrada.request.params.toString()).toBe(esperado);
    filtrada.flush(pedidos);
    await tela.whenStable();

    URL.createObjectURL = vi.fn(() => 'blob:teste');
    const baixado = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
    await clicar('Baixar Excel');
    await clicar('Gerando');
    const excel = api.expectOne((r) => r.url === '/api/relatorios/pedidos/excel');
    expect(excel.request.params.toString()).toBe(esperado);
    excel.flush(new Blob());
    expect(baixado).toHaveBeenCalledOnce();
  });

  it('não consulta com período inválido e mostra a recusa do Excel', async () => {
    await abrir(RelatorioProducao);
    (await consulta('producao')).flush({ producoes: [], totais: [], pesoTotalGramas: 0 });
    await tela.whenStable();
    expect(texto()).toContain('Nenhuma produção no período.');

    await clicar('Baixar Excel');
    api
      .expectOne((r) => r.url === '/api/relatorios/producao/excel')
      .flush(new Blob([JSON.stringify({ detail: 'Falhou.' })]), {
        status: 409,
        statusText: 'Conflict',
      });
    await new Promise((ok) => setTimeout(ok, 50));
    await tela.whenStable();
    expect(texto()).toContain('Falhou.');

    await mudar('de', '2026-12-10');
    await mudar('ate', '2026-12-09');
    await new Promise((ok) => setTimeout(ok, 350));
    api.expectNone((r) => r.url === '/api/relatorios/producao');
    await tela.whenStable();
    expect(texto()).toContain('A data final deve ser igual ou depois da inicial.');
    expect(texto()).not.toContain('Baixar Excel');
  });

  it('produção: mostra o total de cada formato', async () => {
    await abrir(RelatorioProducao);
    (await consulta('producao')).flush({
      producoes: [
        {
          id: 1,
          data: '2026-12-22',
          planejamentoId: null,
          pesoTotalGramas: 64_000,
          itens: [{ ...meio, quantidade: 128 }],
        },
      ],
      totais: [{ ...meio, quantidade: 128, pesoGramas: 64_000 }],
      pesoTotalGramas: 64_000,
    });
    await tela.whenStable();

    expect(texto()).toContain('Total: 64 kg em 1 dia de produção');
    expect(texto()).toContain('Fora do plano');
  });

  it('movimentações: filtra por produto', async () => {
    await abrir(RelatorioMovimentacoes);
    api.expectOne('/api/produtos').flush([{ id: 1, nome: 'Rolo 500 g' }]);
    (await consulta('movimentacoes')).flush({ movimentacoes: [], totais: [] });
    await tela.whenStable();

    await mudar('produto', '1');
    const filtrada = await consulta('movimentacoes');
    expect(filtrada.request.params.get('produtoId')).toBe('1');
    filtrada.flush({
      movimentacoes: [
        {
          ...meio,
          id: 1,
          dataHora: '2026-12-22T12:00:00Z',
          tipo: 'Saida',
          origem: 'VendaBalcao',
          quantidade: 3,
          saldoApos: 7,
          motivo: 'Venda de balcão nº 5',
        },
      ],
      totais: [{ ...meio, entradas: 0, saidas: 3 }],
    });
    await tela.whenStable();
    expect(texto()).toContain('−3');
    expect(texto()).toContain('Venda de balcão nº 5');
  });

  it('estoque: mostra o saldo e imprime', async () => {
    await abrir(RelatorioEstoque);
    api.expectOne('/api/estoque').flush([
      {
        ...meio,
        pesoGramas: 500,
        quantidade: 45,
        estoqueSeguranca: 50,
        produtoAtivo: true,
        abaixoDaSeguranca: true,
      },
    ]);
    await tela.whenStable();
    expect(texto()).toContain('22,5 kg');
    expect(texto()).toContain('Abaixo da segurança');

    window.print = vi.fn();
    await clicar('Imprimir');
    expect(window.print).toHaveBeenCalledOnce();
  });
});
