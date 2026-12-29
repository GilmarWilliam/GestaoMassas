import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { DetalhePlano } from './detalhe-plano';
import { FormConfiguracao } from './form-configuracao';
import { FormPlano } from './form-plano';
import { ListaPlanos } from './lista-planos';
import { Cobertura, Plano, Simulacao } from './planejamento.service';

registerLocaleData(localePt, 'pt-BR');

const item = (produtoId: number, quantidade: number) => ({
  produtoId,
  produtoNome: produtoId === 1 ? 'Rolo 500 g' : 'Rolo 1 kg',
  quantidade,
});

const produto = {
  demanda: 0,
  estoque: 0,
  jaPlanejado: 0,
  obrigatoria: 0,
  estoqueSeguranca: 0,
  reposicao: 0,
};

const simulacao: Simulacao = {
  hoje: '2026-12-24',
  dataLimite: '2026-12-30',
  capacidadeDiaGramas: 64_000,
  diasDeProducao: ['Monday', 'Thursday'],
  datasOcupadas: ['2026-12-26'],
  produtos: [
    { ...produto, produtoId: 1, produtoNome: 'Rolo 500 g', pesoGramas: 500, obrigatoria: 40 },
    { ...produto, produtoId: 2, produtoNome: 'Rolo 1 kg', pesoGramas: 1000, obrigatoria: 40 },
  ],
  diasMinimos: 1,
  diasParaMeta: 2,
  diasEscolhidos: 1,
  semDistribuicaoExata: false,
  dias: [{ data: '2026-12-24', itens: [item(1, 44), item(2, 42)] }],
  pedidos: [{ pedidoId: 5, clienteNome: 'Maria', dataEntrega: '2026-12-28' }],
  pedidosDepois: [],
  haDiasAtrasados: false,
};

const cobertura: Cobertura = {
  pedidoId: 5,
  clienteNome: 'Maria',
  dataEntrega: '2026-12-28',
  status: 'EmProducao',
  produtoId: 1,
  produtoNome: 'Rolo 500 g',
  saldo: 40,
  doEstoque: 0,
  daProducao: 30,
  falta: 10,
  diasDeAtraso: 0,
  ultimaProducao: '2026-12-24',
  situacao: 'Parcial',
};

const plano: Plano = {
  id: 3,
  dataLimite: '2026-12-30',
  capacidadeDiaGramas: 64_000,
  status: 'Confirmado',
  observacao: null,
  versao: 2,
  precisaRedistribuir: false,
  dias: [
    {
      id: 8,
      data: '2026-12-22',
      status: 'Previsto',
      atrasado: true,
      producaoId: null,
      produzidoEm: null,
      itens: [item(1, 44), item(2, 42)],
    },
  ],
  produtos: [
    {
      ...item(1, 0),
      meta: 44,
      produzido: 0,
      restante: 44,
      planejado: 0,
      necessidadeNaConfirmacao: 40,
      necessidadeAgora: 40,
    },
  ],
  cobertura: [cobertura],
};

const semAfetados = { pedidos: [], sobras: [] };

describe('Planejamento', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

  const esperar = (ms: number) => new Promise((ok) => setTimeout(ok, ms));
  const texto = () => html.textContent!.replace(/\s+/g, ' ');
  const botao = (rotulo: string) =>
    [...html.querySelectorAll('button')].find(
      (b) => b.textContent!.trim() === rotulo || b.getAttribute('aria-label') === rotulo,
    )!;
  const pedido = (url: string) => api.expectOne((r) => r.url === `/api/planejamentos${url}`);

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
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

  async function clicar(rotulo: string): Promise<void> {
    botao(rotulo).click();
    await tela.whenStable();
  }

  async function preencher(id: string, valor: string): Promise<void> {
    const campo = html.querySelector<HTMLInputElement>(`[id="${id}"]`)!;
    campo.value = valor;
    campo.dispatchEvent(new Event(campo.type === 'date' ? 'change' : 'input'));
    await tela.whenStable();
  }

  async function avaliar(resposta: object = semAfetados): Promise<void> {
    await esperar(350);
    pedido('/avaliacao').flush(resposta);
    await tela.whenStable();
  }

  describe('plano novo', () => {
    async function abrirNovo(dados: Partial<Simulacao> = {}): Promise<void> {
      await abrir(FormPlano);
      pedido('/simulacao').flush(simulacao);
      await preencher('limite', '2026-12-30');
      pedido('/simulacao').flush({ ...simulacao, ...dados });
      await tela.whenStable();
    }

    it('mostra a sugestão e recomenda os dias da meta, sem marcá-los', async () => {
      await abrirNovo();
      await avaliar();

      expect(texto()).toContain('Fechado: 64 kg');
      expect(texto()).toContain('o recomendado é 2 dias');
      expect(html.querySelectorAll('fieldset').length).toBe(1);

      await clicar('Usar 2 dias');
      const envio = pedido('/simulacao');
      expect(envio.request.params.get('dias')).toBe('2');
      envio.flush(simulacao);
      await avaliar();
    });

    it('não deixa planejar menos dias que o mínimo', async () => {
      await abrirNovo();
      await avaliar();
      expect(botao('Um dia a menos').disabled).toBe(true);
    });

    it('só confirma com cada dia em 64 kg e os pedidos cobertos', async () => {
      await abrirNovo();
      await avaliar();

      await preencher('q0-1', '38');
      expect(texto()).toContain('Faltam 3 kg');
      expect(texto()).toContain('2 × Rolo 500 g');
      expect(botao('Confirmar plano').disabled).toBe(true);

      await preencher('q0-1', '48');
      expect(texto()).toContain('Passou 2 kg');
      await preencher('q0-1', 'x');
      expect(texto()).toContain('Digite só números.');

      await preencher('q0-1', '40');
      await preencher('q0-2', '44');
      await avaliar();
      expect(botao('Confirmar plano').disabled).toBe(false);
    });

    it('recusa data passada, ocupada ou repetida e só avisa fora dos dias configurados', async () => {
      const dois = [...simulacao.dias, { ...simulacao.dias[0], data: '2026-12-28' }];
      await abrirNovo({ dias: dois, diasEscolhidos: 2 });

      await preencher('data0', '2026-12-23');
      expect(texto()).toContain('Essa data já passou.');
      await preencher('data0', '2026-12-26');
      expect(texto()).toContain('Já existe produção nessa data.');
      await preencher('data0', '2026-12-28');
      expect(texto()).toContain('Use uma data diferente');
      expect(botao('Confirmar plano').disabled).toBe(true);

      await preencher('data0', '2026-12-25');
      expect(texto()).toContain('fora dos dias de produção configurados');
      await avaliar();
      expect(botao('Confirmar plano').disabled).toBe(false);
    });

    it('avisa atraso e segurança não atingida, e confirma uma única vez', async () => {
      await abrirNovo();
      await avaliar({
        pedidos: [{ ...cobertura, falta: 0, diasDeAtraso: 2 }],
        sobras: [{ ...item(1, 0), sobra: 4, estoqueSeguranca: 8 }],
      });
      expect(texto()).toContain('atrasa 2 dias');
      expect(texto()).toContain('4 de 8 (abaixo da meta)');

      await clicar('Confirmar plano');
      botao('Salvando…').click();
      const envio = pedido('');
      expect(envio.request.body).toEqual({
        chave: expect.any(String),
        dataLimite: '2026-12-30',
        observacao: '',
        dias: [
          {
            data: '2026-12-24',
            itens: [
              { produtoId: 1, quantidade: 44 },
              { produtoId: 2, quantidade: 42 },
            ],
          },
        ],
        necessidadeConferida: [
          { produtoId: 1, quantidade: 40 },
          { produtoId: 2, quantidade: 40 },
        ],
      });
      envio.flush({ detail: 'Os pedidos mudaram.' }, { status: 409, statusText: 'Conflict' });
      await tela.whenStable();
      expect(texto()).toContain('Os pedidos mudaram.');

      await clicar('Calcular de novo');
      pedido('/simulacao').flush(simulacao);
      await avaliar();
      await clicar('Confirmar plano');
      pedido('').flush(plano);
      expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/planejamento/3');
    });

    it('sem necessidade, informa que não é preciso produzir', async () => {
      await abrirNovo({ dias: [], diasMinimos: 0, diasParaMeta: 0, diasEscolhidos: 0 });
      expect(texto()).toContain('Não é preciso produzir');
      expect(botao('Confirmar plano')).toBeUndefined();
    });
  });

  it('ajusta partindo dos dias atuais do plano e envia a versão', async () => {
    await abrir(FormPlano, '3');
    pedido('/3').flush(plano);
    const simulado = pedido('/simulacao');
    expect(simulado.request.params.get('planejamentoId')).toBe('3');
    simulado.flush({ ...simulacao, dias: [] });
    await tela.whenStable();
    expect(html.querySelector<HTMLInputElement>('#data0')!.value).toBe('2026-12-22');
    expect(texto()).toContain('Essa data já passou.');

    await preencher('data0', '2026-12-28');
    await avaliar();
    await clicar('Salvar ajustes');
    const envio = pedido('/3');
    expect(envio.request.method).toBe('PUT');
    expect(envio.request.body).toMatchObject({ versao: 2, dias: [{ data: '2026-12-28' }] });
    envio.flush(plano);
  });

  describe('detalhe', () => {
    async function abrirDetalhe(): Promise<void> {
      await abrir(DetalhePlano, '3');
      pedido('/3').flush(plano);
      await tela.whenStable();
    }

    it('mostra o dia atrasado e muda a data depois de avaliar', async () => {
      await abrirDetalhe();
      expect(texto()).toContain('Passou da data');
      expect(texto()).toContain('não cobre mais tudo');
      expect(texto()).toContain('Faltam 10.');

      await clicar('Mudar a data de 22/12');
      expect(botao('Salvar nova data').disabled).toBe(true);
      await preencher('nova-data', '2026-12-30');
      const avaliacao = pedido('/3/dias/8/avaliacao');
      expect(avaliacao.request.params.get('novaData')).toBe('2026-12-30');
      avaliacao.flush({ pedidos: [{ ...cobertura, falta: 0, diasDeAtraso: 1 }], sobras: [] });
      await tela.whenStable();
      expect(texto()).toContain('atrasa 1 dia');

      await clicar('Salvar nova data');
      const envio = pedido('/3/dias/8/reagendar');
      expect(envio.request.body).toEqual({ versao: 2, novaData: '2026-12-30' });
      envio.flush({ ...plano, dias: [{ ...plano.dias[0], atrasado: false }] });
      await tela.whenStable();
      expect(texto()).not.toContain('Passou da data');
    });

    it('dispensa e cancela só depois de perguntar', async () => {
      await abrirDetalhe();
      await clicar('Dispensar 22/12');
      pedido('/3/dias/8/avaliacao').flush(semAfetados);
      await tela.whenStable();
      await clicar('Deixar como está');

      await clicar('Cancelar plano');
      await clicar('Sim, cancelar o plano');
      pedido('/3/cancelar').flush({ ...plano, status: 'Cancelado', cobertura: [], produtos: [] });
      await tela.whenStable();
      expect(texto()).not.toContain('Ajustar plano');
    });
  });

  it('lista os planos em aberto, alerta o atraso e mostra a situação dos pedidos', async () => {
    await abrir(ListaPlanos);
    await esperar(10);
    const lista = pedido('');
    expect(lista.request.params.get('status')).toBe('Confirmado');
    lista.flush({
      itens: [{ ...plano, totais: [item(1, 44)] }],
      total: 1,
      pagina: 1,
      tamanhoPagina: 20,
    });
    pedido('/cobertura').flush([cobertura]);
    await tela.whenStable();

    expect(texto()).toContain('Há produção que passou da data.');
    expect(texto()).toContain('Resolver plano nº 3');
    expect(texto()).toContain('Falta uma parte');
  });

  it('configura os dias da semana e exige ao menos um', async () => {
    await abrir(FormConfiguracao);
    api
      .expectOne('/api/configuracao')
      .flush({ capacidadeDiaGramas: 64_000, diasDeProducao: ['Monday'] });
    await tela.whenStable();
    const dias = html.querySelectorAll<HTMLInputElement>('input[type=checkbox]');
    expect(html.querySelector<HTMLInputElement>('#capacidade')!.value).toBe('64');

    dias[1].click();
    await tela.whenStable();
    expect(texto()).toContain('Marque ao menos um dia');
    await clicar('Salvar');

    dias[4].click();
    await clicar('Salvar');
    const envio = api.expectOne('/api/configuracao');
    expect(envio.request.body).toEqual({
      capacidadeDiaGramas: 64_000,
      diasDeProducao: ['Thursday'],
    });
    envio.flush(envio.request.body);
  });

  it('mostra o andamento e avisa quando é preciso redistribuir', async () => {
    await abrir(DetalhePlano, '3');
    pedido('/3').flush({
      ...plano,
      precisaRedistribuir: true,
      dias: [
        {
          ...plano.dias[0],
          atrasado: false,
          status: 'Realizado',
          producaoId: 12,
          produzidoEm: '2026-12-23',
        },
        { ...plano.dias[0], id: 9, data: '2026-12-26', atrasado: false },
      ],
      produtos: [{ ...plano.produtos[0], meta: 130, produzido: 50, restante: 80 }],
    } satisfies Plano);
    await tela.whenStable();

    expect(texto()).toContain('Redistribuição necessária');
    expect(texto()).toContain('1 dia feito, falta 1 dia.');
    expect(texto()).toContain('Rolo 500 g1305080');
    expect(texto()).toContain('Feitoem 23/12/2026');
    expect(html.querySelector('a[href="/producao/12"]')).toBeTruthy();
    await clicar('Encerrar plano');
    expect(texto()).toContain('O que já foi produzido continua no estoque');
  });
});
