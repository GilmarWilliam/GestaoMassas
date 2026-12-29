import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { DEFAULT_CURRENCY_CODE, LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { DetalhePedido } from './detalhe-pedido';
import { FormPedido } from './form-pedido';
import { ListaPedidos } from './lista-pedidos';
import { Pedido } from './pedidos.service';

registerLocaleData(localePt, 'pt-BR');

const produto = { pesoGramas: 500, estoqueSeguranca: 0, ativo: true };
const produtos = [
  { ...produto, id: 1, nome: 'Rolo 500 g', precoVenda: 7.9 },
  { ...produto, id: 2, nome: 'Rolo 1 kg', precoVenda: 12.5 },
  { ...produto, id: 3, nome: 'Antigo', precoVenda: 5, ativo: false },
];

const pedido: Pedido = {
  id: 5,
  tipo: 'Encomenda',
  clienteId: 7,
  clienteNome: 'Maria',
  dataPedido: '2026-12-23',
  dataEntregaPrevista: '2026-12-26',
  status: 'Pendente',
  observacoes: null,
  versao: 4,
  itens: [
    {
      produtoId: 1,
      produtoNome: 'Rolo 500 g',
      quantidade: 20,
      precoUnitario: 7,
      valorTotal: 140,
      quantidadeEntregue: 0,
      quantidadeCancelada: 0,
      saldo: 20,
    },
  ],
  valorTotal: 140,
  valorEfetivo: 140,
};

describe('Pedidos', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

  const esperar = (ms: number) => new Promise((ok) => setTimeout(ok, ms));
  const texto = () => html.textContent!.replace(/\s+/g, ' ');
  const conflito = { status: 409, statusText: 'Conflict' };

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

  function preencher(valores: Record<string, string>): void {
    for (const [id, valor] of Object.entries(valores)) {
      const campo = html.querySelector<HTMLInputElement>(`#${id}`)!;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    }
  }

  async function clicar(rotulo: string): Promise<void> {
    [...html.querySelectorAll('button')].find((b) => b.textContent!.includes(rotulo))!.click();
    await tela.whenStable();
  }

  const enviar = () => html.querySelector('form')!.dispatchEvent(new Event('submit'));

  describe('formulário', () => {
    async function abrirNovo(): Promise<void> {
      await abrir(FormPedido);
      api.expectOne('/api/produtos').flush(produtos);
      await tela.whenStable();
    }

    async function abrirEdicao(dados: Pedido): Promise<void> {
      await abrir(FormPedido, '5');
      api.expectOne('/api/produtos').flush(produtos);
      api.expectOne('/api/pedidos/5').flush(dados);
      await tela.whenStable();
    }

    async function escolherMaria(): Promise<void> {
      preencher({ cliente: 'mar' });
      await esperar(350);
      const busca = api.expectOne((r) => r.url === '/api/clientes');
      expect(busca.request.params.get('ativo')).toBe('true');
      busca.flush({
        itens: [{ id: 7, nome: 'Maria', telefone: null }],
        total: 1,
        pagina: 1,
        tamanhoPagina: 20,
      });
      await tela.whenStable();
      await clicar('Maria');
    }

    it('mostra os produtos ativos com o preço do cadastro', async () => {
      await abrirNovo();

      expect(html.querySelectorAll('.produto').length).toBe(2);
      expect(html.querySelector<HTMLInputElement>('#preco0')!.value).toBe('7,90');
      expect(texto()).not.toContain('Antigo');
    });

    it('cadastra só os produtos com quantidade, com o preço alterado', async () => {
      await abrirNovo();
      await escolherMaria();
      preencher({
        dataPedido: '2026-12-23',
        dataEntregaPrevista: '2026-12-26',
        quantidade0: '20',
        preco0: '7',
      });
      await tela.whenStable();
      expect(texto()).toContain('Total: R$ 140,00');

      enviar();
      enviar();
      const envio = api.expectOne('/api/pedidos');
      expect(envio.request.body).toEqual({
        chave: expect.any(String),
        clienteId: 7,
        dataPedido: '2026-12-23',
        dataEntregaPrevista: '2026-12-26',
        observacoes: '',
        itens: [{ produtoId: 1, quantidade: 20, precoUnitario: 7 }],
      });
      envio.flush(pedido);
      expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/pedidos/5');
    });

    it('aponta o que falta e não envia', async () => {
      await abrirNovo();
      enviar();
      await tela.whenStable();

      expect(texto()).toContain('Escolha o cliente.');
      expect(texto()).toContain('Informe a data de entrega.');
      expect(texto()).toContain('Informe a quantidade de ao menos um produto.');
    });

    it('recusa entrega antes do pedido e quantidade inválida', async () => {
      await abrirNovo();
      await escolherMaria();
      preencher({ dataPedido: '2026-12-23', dataEntregaPrevista: '2026-12-22', quantidade0: '1' });
      enviar();
      await tela.whenStable();
      expect(texto()).toContain('A entrega não pode ser antes da data do pedido.');

      preencher({ dataEntregaPrevista: '2026-12-23', quantidade1: '1,5' });
      enviar();
      await tela.whenStable();
      expect(texto()).toContain('Digite só números.');
    });

    it('edita mantendo o preço do pedido e o produto inativo, e envia a versão', async () => {
      const inativo = { ...pedido.itens[0], produtoId: 3, produtoNome: 'Antigo', quantidade: 2 };
      await abrirEdicao({ ...pedido, itens: [...pedido.itens, inativo] });
      expect(html.querySelector<HTMLInputElement>('#preco0')!.value).toBe('7,00');
      expect(texto()).toContain('Antigo');

      preencher({ quantidade0: '' });
      enviar();
      const envio = api.expectOne('/api/pedidos/5');
      expect(envio.request.body).toMatchObject({
        versao: 4,
        itens: [{ produtoId: 3, quantidade: 2, precoUnitario: 7 }],
      });
      envio.flush({ detail: 'Este registro foi alterado.' }, conflito);
      await tela.whenStable();
      expect(texto()).toContain('Este registro foi alterado.');
    });

    it('trava o preço depois da primeira entrega', async () => {
      const item = { ...pedido.itens[0], quantidadeEntregue: 5, saldo: 15 };
      await abrirEdicao({ ...pedido, status: 'Confirmado', itens: [item] });
      expect(html.querySelector<HTMLInputElement>('#preco0')!.disabled).toBe(true);
      expect(html.querySelector<HTMLInputElement>('#preco1')!.disabled).toBe(false);

      preencher({ quantidade0: '12' });
      enviar();
      const envio = api.expectOne('/api/pedidos/5');
      expect(envio.request.body.itens).toEqual([
        { produtoId: 1, quantidade: 12, precoUnitario: 7 },
      ]);
      envio.flush(pedido);
    });

    it('não abre a edição de um pedido cancelado', async () => {
      await abrirEdicao({ ...pedido, status: 'Cancelado' });

      expect(html.querySelector('form')).toBeNull();
      expect(texto()).toContain('está cancelado');
    });
  });

  describe('detalhe', () => {
    async function abrirDetalhe(dados = pedido): Promise<void> {
      await abrir(DetalhePedido, '5');
      api.expectOne('/api/pedidos/5').flush(dados);
      await tela.whenStable();
    }

    it('confirma um pedido pendente uma única vez', async () => {
      await abrirDetalhe();
      expect(texto()).toContain('26/12/2026 (sábado)');
      expect(texto()).toContain('ainda não foi confirmado');

      await clicar('Confirmar pedido');
      await clicar('Confirmar pedido');
      const envio = api.expectOne('/api/pedidos/5/confirmar');
      expect(envio.request.body).toEqual({ versao: 4 });
      envio.flush({ ...pedido, status: 'Confirmado', versao: 5 });
      await tela.whenStable();
      api.expectOne('/api/pedidos/5/entregas').flush([]);

      expect(texto()).not.toContain('Confirmar pedido');
      expect(texto()).toContain('Confirmado');
    });

    it('só cancela depois de perguntar', async () => {
      await abrirDetalhe();
      await clicar('Cancelar pedido');
      api.expectNone('/api/pedidos/5/cancelar');

      await clicar('Não, manter');
      await clicar('Cancelar pedido');
      await clicar('Sim, cancelar');
      api.expectOne('/api/pedidos/5/cancelar').flush({ ...pedido, status: 'Cancelado', versao: 5 });
      await tela.whenStable();
      api.expectOne('/api/pedidos/5/entregas').flush([]);

      expect(texto()).not.toContain('Editar');
      expect(texto()).toContain('Cancelado');
    });

    it('recarrega o pedido quando ele mudou, mantendo o aviso', async () => {
      await abrirDetalhe();
      await clicar('Confirmar pedido');
      api
        .expectOne('/api/pedidos/5/confirmar')
        .flush({ detail: 'Este registro foi alterado.' }, conflito);
      api.expectOne('/api/pedidos/5').flush({ ...pedido, clienteNome: 'Joana', versao: 9 });
      await tela.whenStable();

      expect(texto()).toContain('Este registro foi alterado.');
      expect(texto()).toContain('Joana');
    });
  });

  it('abre a lista já filtrada pelo atalho do início', async () => {
    tela = TestBed.createComponent(ListaPedidos);
    html = tela.nativeElement;
    tela.componentRef.setInput('situacao', 'aguardando');
    await tela.whenStable();
    await esperar(10);

    const busca = api.expectOne((r) => r.url === '/api/pedidos');
    expect(busca.request.params.getAll('status')).toEqual(['Confirmado', 'EmProducao', 'Pronto']);
    expect(html.querySelector('select')!.value).toBe('aguardando');
    busca.flush({ itens: [], total: 0, pagina: 1, tamanhoPagina: 20 });
  });

  it('lista os pedidos em aberto e aplica os filtros', async () => {
    const pedidoDaLista = () => api.expectOne((r) => r.url === '/api/pedidos');
    const pagina = { itens: [pedido], total: 1, pagina: 1, tamanhoPagina: 20 };
    await abrir(ListaPedidos);
    await esperar(10);

    const inicial = pedidoDaLista();
    expect(inicial.request.params.getAll('status')).toEqual([
      'Pendente',
      'Confirmado',
      'EmProducao',
      'Pronto',
    ]);
    inicial.flush(pagina);
    await tela.whenStable();
    expect(texto()).toContain('26/12/2026');
    expect(texto()).toContain('20 × Rolo 500 g');
    expect(texto()).toContain('R$ 140,00');

    const de = html.querySelector<HTMLInputElement>('#de')!;
    de.value = '2026-12-24';
    de.dispatchEvent(new Event('change'));
    const situacao = html.querySelector('select')!;
    situacao.value = 'todos';
    situacao.dispatchEvent(new Event('change'));
    await tela.whenStable();
    await esperar(10);

    const filtrado = pedidoDaLista();
    expect(filtrado.request.params.get('entregaDe')).toBe('2026-12-24');
    expect(filtrado.request.params.has('status')).toBe(false);
    filtrado.flush(pagina);
  });
});
