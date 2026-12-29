import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { DEFAULT_CURRENCY_CODE, LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { DetalhePedido } from '../pedidos/detalhe-pedido';
import { Pedido } from '../pedidos/pedidos.service';
import { FormBalcao } from './form-balcao';
import { FormEntrega } from './form-entrega';

registerLocaleData(localePt, 'pt-BR');

const item = { precoUnitario: 7, valorTotal: 0, quantidadeCancelada: 0 };
/** O exemplo da modelagem: 20 e 10 pedidos, 10 e 5 já entregues. */
const pedido: Pedido = {
  id: 5,
  tipo: 'Encomenda',
  clienteId: 7,
  clienteNome: 'Maria',
  dataPedido: '2026-12-01',
  dataEntregaPrevista: '2026-12-26',
  status: 'Pronto',
  observacoes: null,
  versao: 4,
  itens: [
    {
      ...item,
      produtoId: 1,
      produtoNome: '500 g',
      quantidade: 20,
      quantidadeEntregue: 10,
      saldo: 10,
    },
    { ...item, produtoId: 2, produtoNome: '1 kg', quantidade: 10, quantidadeEntregue: 5, saldo: 5 },
  ],
  valorTotal: 210,
  valorEfetivo: 210,
};
const entrega = {
  id: 9,
  pedidoId: 5,
  clienteNome: 'Maria',
  data: '2026-12-24',
  status: 'Confirmada',
  observacao: null,
  criadoEm: '2026-12-24T10:00:00Z',
  estornadaEm: null,
  motivoEstorno: null,
  itens: [{ produtoId: 1, produtoNome: '500 g', quantidade: 10 }],
};
const saldos = [
  { produtoId: 1, quantidade: 30 },
  { produtoId: 2, quantidade: 3 },
];
const afetado = {
  pedidoId: 8,
  clienteNome: 'Joana',
  dataEntrega: '2026-12-25',
  produtoNome: '500 g',
  falta: 4,
  diasDeAtraso: 0,
};

describe('Entregas', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

  const texto = () => html.textContent!.replace(/\s+/g, ' ');
  const conflito = { status: 409, statusText: 'Conflict' };
  const botao = (rotulo: string) =>
    [...html.querySelectorAll('button')].find((b) => b.textContent!.includes(rotulo))!;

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
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => api.verify());

  async function abrir(componente: Type<unknown>, id?: string): Promise<void> {
    tela = TestBed.createComponent(componente);
    html = tela.nativeElement;
    if (id) {
      tela.componentRef.setInput('id', id);
    }
    await tela.whenStable();
  }

  async function preencher(id: string, valor: string): Promise<void> {
    const campo = html.querySelector<HTMLInputElement>(`#${id}`)!;
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
    await tela.whenStable();
  }

  async function clicar(rotulo: string): Promise<void> {
    botao(rotulo).click();
    await tela.whenStable();
  }

  /** Espera a pausa da digitação e responde quem é afetado. */
  async function avaliar(pedidos: object[]) {
    await new Promise((ok) => setTimeout(ok, 350));
    const chamada = api.expectOne('/api/entregas/avaliacao');
    chamada.flush(pedidos);
    await tela.whenStable();
    return chamada.request.body;
  }

  describe('entrega de um pedido', () => {
    async function abrirEntrega(dados: Pedido = pedido): Promise<void> {
      await abrir(FormEntrega, '5');
      api.expectOne('/api/pedidos/5').flush(dados);
      api.expectOne('/api/estoque').flush(saldos);
      await tela.whenStable();
    }

    it('sugere o que falta e há no estoque, e avisa sem impedir', async () => {
      await abrirEntrega();
      expect(html.querySelector<HTMLInputElement>('#quantidade0')!.value).toBe('10');
      expect(html.querySelector<HTMLInputElement>('#quantidade1')!.value).toBe('3');
      expect(texto()).toContain('Falta entregar: 5 · No estoque: 3');
      expect(botao('Registrar').disabled).toBe(true);

      expect(await avaliar([afetado])).toEqual({
        pedidoId: 5,
        itens: [
          { produtoId: 1, quantidade: 10 },
          { produtoId: 2, quantidade: 3 },
        ],
      });
      expect(texto()).toContain('Joana, entrega em 25/12');
      expect(botao('Registrar').disabled).toBe(false);
    });

    it('registra uma única vez e repete a mesma chave na nova tentativa', async () => {
      await abrirEntrega();
      await avaliar([]);

      await clicar('Registrar');
      html.querySelector('form')!.dispatchEvent(new Event('submit'));
      const envio = api.expectOne('/api/pedidos/5/entregas');
      expect(envio.request.body.versao).toBe(4);
      expect(envio.request.body.itens.length).toBe(2);
      envio.flush({ detail: 'Não há estoque suficiente.' }, conflito);
      await tela.whenStable();
      expect(texto()).toContain('Não há estoque suficiente.');

      await clicar('Registrar');
      const repetido = api.expectOne('/api/pedidos/5/entregas');
      expect(repetido.request.body.chave).toBe(envio.request.body.chave);
      repetido.flush(entrega);
      expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/pedidos/5');
    });

    it('recusa quantidade acima do que falta ou do estoque', async () => {
      await abrirEntrega();
      await preencher('quantidade0', '11');
      expect(texto()).toContain('Faltam só 10 neste pedido.');
      await preencher('quantidade0', '');
      await preencher('quantidade1', '4');
      expect(texto()).toContain('Há só 3 no estoque.');
      await preencher('quantidade1', '');
      expect(botao('Registrar').disabled).toBe(true);
    });

    it('não abre para pedido pendente', async () => {
      await abrirEntrega({ ...pedido, status: 'Pendente' });
      expect(html.querySelector('form')).toBeNull();
      expect(texto()).toContain('Confirme o pedido');
    });
  });

  it('vende no balcão com o preço alterado, sem cliente', async () => {
    await abrir(FormBalcao);
    const base = { pesoGramas: 500, estoqueSeguranca: 0, precoVenda: 7.9 };
    api.expectOne('/api/produtos').flush([
      { ...base, id: 1, nome: '500 g', ativo: true },
      { ...base, id: 3, nome: 'Antigo', ativo: false },
    ]);
    api.expectOne('/api/estoque').flush(saldos);
    await tela.whenStable();
    expect(texto()).not.toContain('Antigo');
    expect(html.querySelector<HTMLInputElement>('#preco0')!.value).toBe('7,90');

    await preencher('quantidade0', '3');
    await preencher('preco0', '7,50');
    expect(texto()).toContain('R$ 22,50');
    expect(await avaliar([])).toEqual({ pedidoId: null, itens: [{ produtoId: 1, quantidade: 3 }] });

    await clicar('Registrar venda');
    await clicar('Registrando');
    const envio = api.expectOne('/api/entregas/balcao');
    expect(envio.request.body).toEqual({
      chave: expect.any(String),
      comprador: '',
      itens: [{ produtoId: 1, quantidade: 3, precoUnitario: 7.5 }],
    });
    envio.flush({ ...entrega, pedidoId: 12 });
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/pedidos/12');
  });

  describe('no detalhe do pedido', () => {
    async function abrirDetalhe(): Promise<void> {
      await abrir(DetalhePedido, '5');
      api.expectOne('/api/pedidos/5').flush(pedido);
      await tela.whenStable();
      api.expectOne('/api/pedidos/5/entregas').flush([entrega]);
      await tela.whenStable();
    }

    it('mostra a entrega parcial e encerra o que falta depois de perguntar', async () => {
      await abrirDetalhe();
      expect(texto()).toContain('Entrega parcial');
      expect(texto()).toContain('10 × 500 g');
      expect(texto()).not.toContain('Cancelar pedido');

      await clicar('Encerrar sem entregar');
      api.expectNone('/api/pedidos/5/encerrar');
      await clicar('Sim, encerrar');
      api.expectOne('/api/pedidos/5/encerrar').flush({
        ...pedido,
        status: 'Encerrado',
        versao: 5,
        valorEfetivo: 105,
        itens: pedido.itens.map((x) => ({ ...x, quantidadeCancelada: x.saldo, saldo: 0 })),
      });
      await tela.whenStable();
      api.expectOne('/api/pedidos/5/entregas').flush([entrega]);
      await tela.whenStable();

      expect(texto()).toContain('Sem o que foi cancelado: R$ 105,00');
      expect(texto()).not.toContain('Registrar entrega');
      expect(texto()).not.toContain('Entrega parcial');
    });

    it('estorna com motivo, uma única vez, e atualiza o pedido', async () => {
      await abrirDetalhe();
      await clicar('Estornar');
      expect(botao('Sim, estornar').disabled).toBe(true);
      await preencher('motivo', 'Cliente errado');
      await clicar('Sim, estornar');
      html.querySelector('form')!.dispatchEvent(new Event('submit'));

      const envio = api.expectOne('/api/entregas/9/estornar');
      expect(envio.request.body).toEqual({ motivo: 'Cliente errado' });
      envio.flush({ ...entrega, status: 'Estornada' });
      api.expectOne('/api/pedidos/5').flush({ ...pedido, status: 'Confirmado', versao: 5 });
      await tela.whenStable();
      api
        .expectOne('/api/pedidos/5/entregas')
        .flush([{ ...entrega, status: 'Estornada', motivoEstorno: 'Cliente errado' }]);
      await tela.whenStable();

      expect(texto()).toContain('Estornada');
      expect(texto()).toContain('Cliente errado');
    });
  });
});
