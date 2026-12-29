import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { DetalheProducao } from './detalhe-producao';
import { FormProducao } from './form-producao';
import { PedidosCobertos } from './pedidos-cobertos';
import { AvaliacaoDaProducao, FormularioDaProducao, Producao } from './producao.service';

registerLocaleData(localePt, 'pt-BR');

const itens = (meio: number, quilo: number) => [
  { produtoId: 1, produtoNome: 'Rolo 500 g', quantidade: meio },
  { produtoId: 2, produtoNome: 'Rolo 1 kg', quantidade: quilo },
];
const enviados = (meio: number, quilo: number) => [
  { produtoId: 1, quantidade: meio },
  { produtoId: 2, quantidade: quilo },
];
const dia = (id: number, data: string, meio: number, quilo: number) => ({
  id,
  planejamentoId: 3,
  data,
  atrasado: false,
  capacidadeDiaGramas: 64_000,
  itens: itens(meio, quilo),
});

const formulario: FormularioDaProducao = {
  hoje: '2026-12-24',
  data: '2026-12-24',
  producaoNaData: null,
  capacidadeDiaGramas: 64_000,
  produtos: [
    { id: 1, nome: 'Rolo 500 g', pesoGramas: 500 },
    { id: 2, nome: 'Rolo 1 kg', pesoGramas: 1000 },
  ],
  dias: [dia(8, '2026-12-24', 66, 31), dia(9, '2026-12-26', 64, 32)],
  datasOcupadas: ['2026-12-24', '2026-12-26'],
};

const semEfeito: AvaliacaoDaProducao = {
  precisaRedistribuir: false,
  proposta: [],
  pedidos: [],
  sobras: [],
};
const comProposta = {
  ...semEfeito,
  precisaRedistribuir: true,
  proposta: [dia(9, '2026-12-26', 80, 24)],
};

const producao: Producao = {
  id: 12,
  data: '2026-12-24',
  status: 'Confirmada',
  planejamentoId: 3,
  itens: itens(50, 39),
  pesoTotalGramas: 64_000,
  observacao: null,
  criadoEm: '2026-12-24T12:00:00Z',
  estornadaEm: null,
  motivoEstorno: null,
  dataPrevista: '2026-12-24',
  voltaAoPlano: true,
  precisaDeNovaData: false,
};

describe('Produção', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

  const texto = () => html.textContent!.replace(/\s+/g, ' ');
  const botao = (rotulo: string) =>
    [...html.querySelectorAll('button')].find((b) => b.textContent!.trim() === rotulo)!;
  const pedido = (url: string) => api.expectOne((r) => r.url === `/api/producoes${url}`);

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

  async function abrirFormulario(dados: Partial<FormularioDaProducao> = {}): Promise<void> {
    await abrir(FormProducao);
    pedido('/formulario').flush({ ...formulario, ...dados });
    await tela.whenStable();
  }

  async function clicar(rotulo: string): Promise<void> {
    botao(rotulo).click();
    await tela.whenStable();
  }

  async function escolher(indice: number): Promise<void> {
    html.querySelectorAll<HTMLInputElement>('input[name="escolha"]')[indice].click();
    await tela.whenStable();
  }

  async function preencher(id: string, valor: string): Promise<void> {
    const campo = html.querySelector<HTMLInputElement>(`[id="${id}"]`)!;
    campo.value = valor;
    campo.dispatchEvent(new Event(campo.type === 'date' ? 'change' : 'input'));
    await tela.whenStable();
  }

  async function avaliar(resposta: AvaliacaoDaProducao) {
    await new Promise((ok) => setTimeout(ok, 350));
    const envio = pedido('/avaliacao');
    envio.flush(resposta);
    await tela.whenStable();
    return envio.request.body;
  }

  it('traz o previsto para a data e registra uma vez só', async () => {
    await abrirFormulario();
    expect(html.querySelector<HTMLInputElement>('#feito-1')!.value).toBe('66');
    expect(texto()).toContain('Fechado: 64 kg');
    expect(texto()).not.toContain('fora do plano');
    expect(botao('Registrar produção').disabled).toBe(true);

    await avaliar(semEfeito);
    botao('Registrar produção').click();
    botao('Registrar produção').click();

    const envio = pedido('');
    expect(envio.request.body).toMatchObject({
      data: '2026-12-24',
      diaId: 8,
      itens: enviados(66, 31),
      novaDataDoOutroDia: null,
      redistribuicao: null,
    });
    expect(envio.request.body.chave).toBeTruthy();
    envio.flush(producao);
  });

  it('não registra com o peso errado', async () => {
    await abrirFormulario();
    await avaliar(semEfeito);
    await preencher('feito-1', '50');
    expect(texto()).toContain('Faltam 8 kg');
    expect(botao('Registrar produção').disabled).toBe(true);
    await preencher('feito-2', '45');
    expect(texto()).toContain('Passou 6 kg');
  });

  it('propõe a nova divisão e envia o que ela ajustar', async () => {
    await abrirFormulario();
    await avaliar(semEfeito);
    await preencher('feito-1', '50');
    await preencher('feito-2', '39');
    await avaliar(comProposta);
    expect(html.querySelector<HTMLInputElement>('#dia0-1')!.value).toBe('80');

    // Os avisos consideram a divisão proposta.
    expect((await avaliar(comProposta)).redistribuicao).toEqual([
      { diaId: 9, itens: enviados(80, 24) },
    ]);

    await preencher('dia0-1', '78');
    expect(botao('Registrar produção').disabled).toBe(true);
    await preencher('dia0-2', '25');
    await avaliar(comProposta);
    await clicar('Registrar produção');

    const envio = pedido('');
    expect(envio.request.body.redistribuicao).toEqual([{ diaId: 9, itens: enviados(78, 25) }]);
    envio.flush(producao);
  });

  it('permite manter os próximos dias como estavam', async () => {
    await abrirFormulario();
    await avaliar(comProposta);
    await avaliar(comProposta);
    html.querySelectorAll<HTMLInputElement>('input[name="divisao"]')[1].click();
    await tela.whenStable();
    expect((await avaliar(comProposta)).redistribuicao).toBeNull();
    await clicar('Registrar produção');

    const envio = pedido('');
    expect(envio.request.body.redistribuicao).toBeNull();
    envio.flush(
      { detail: 'Já existe produção registrada em 24/12/2026.' },
      { status: 409, statusText: 'Conflict' },
    );
    await tela.whenStable();
    expect(texto()).toContain('Já existe produção registrada em 24/12/2026.');
  });

  it('pede a nova data do dia que ocupava a data', async () => {
    await abrirFormulario();
    await escolher(1);
    expect(texto()).toContain('E a produção que estava prevista para 24/12?');
    expect(html.querySelector<HTMLInputElement>('#outra-data')!.value).toBe('2026-12-26');

    await preencher('outra-data', '2026-12-24');
    expect(texto()).toContain('Já existe produção nessa data.');
    await preencher('outra-data', '2026-12-28');
    expect(await avaliar(semEfeito)).toMatchObject({
      diaId: 9,
      novaDataDoOutroDia: '2026-12-28',
    });
  });

  it('sem dia previsto na data, pergunta qual foi e aceita fora do plano', async () => {
    await abrirFormulario({ data: '2026-12-23' });
    expect(html.querySelector('#feito-1')).toBeNull();
    await escolher(2);
    await preencher('feito-1', '128');
    expect(await avaliar(semEfeito)).toMatchObject({ diaId: null, itens: enviados(128, 0) });
  });

  it('avisa quando a data já tem produção', async () => {
    await abrirFormulario({ producaoNaData: 12 });
    expect(texto()).toContain('Já existe produção registrada em 24/12/2026');
    expect(html.querySelector('a[href="/producao/12"]')).toBeTruthy();
    expect(html.querySelector('#feito-1')).toBeNull();
  });

  it('estorna com motivo e nova data', async () => {
    await abrir(DetalheProducao, '12');
    pedido('/12').flush({ ...producao, precisaDeNovaData: true });
    await tela.whenStable();
    await clicar('Estornar');
    await preencher('motivo', 'Digitei errado');
    expect(botao('Sim, estornar').disabled).toBe(true);
    await preencher('nova-data', '2026-12-28');
    await clicar('Sim, estornar');

    const envio = pedido('/12/estornar');
    expect(envio.request.body).toEqual({ motivo: 'Digitei errado', novaData: '2026-12-28' });
    envio.flush({ ...producao, status: 'Estornada', motivoEstorno: 'Digitei errado' });
    await tela.whenStable();
    expect(texto()).toContain('Motivo do estornoDigitei errado');
    expect(botao('Estornar')).toBeUndefined();
  });

  it('marca o pedido coberto como pronto e atualiza a lista', async () => {
    await abrir(PedidosCobertos);
    pedido('/pedidos-cobertos').flush([
      {
        pedidoId: 5,
        versao: 2,
        clienteNome: 'Maria',
        dataEntrega: '2026-12-28',
        itens: itens(40, 10),
      },
    ]);
    await tela.whenStable();
    await clicar('Está pronto');

    const envio = api.expectOne('/api/pedidos/5/pronto');
    expect(envio.request.body).toEqual({ versao: 2 });
    envio.flush({});
    pedido('/pedidos-cobertos').flush([]);
    await tela.whenStable();
    expect(texto()).toContain('Nenhum pedido aguardando separação.');
  });
});
