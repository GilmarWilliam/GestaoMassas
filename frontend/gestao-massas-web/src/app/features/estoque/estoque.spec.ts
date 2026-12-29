import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { novaChave } from '../../shared/chave';
import { ConsultaEstoque } from './consulta-estoque';
import { Movimentacao, Saldo } from './estoque.service';
import { FormLancamento } from './form-lancamento';

registerLocaleData(localePt, 'pt-BR');

const saldo: Saldo = {
  produtoId: 1,
  produtoNome: 'Rolo 500 g',
  pesoGramas: 500,
  produtoAtivo: true,
  estoqueSeguranca: 30,
  quantidade: 25,
  possuiHistorico: true,
  abaixoDaSeguranca: true,
};

const perda: Movimentacao = {
  id: 9,
  produtoId: 1,
  produtoNome: 'Rolo 500 g',
  dataHora: '2026-12-23T15:00:00Z',
  tipo: 'Saida',
  origem: 'Perda',
  quantidade: 3,
  saldoApos: 22,
  motivo: 'Rasgou',
};

describe('Estoque', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

  const texto = () => html.textContent!.replace(/\s+/g, ' ');
  const historico = () => api.expectOne((r) => r.url === '/api/estoque/movimentacoes');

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

  async function abrir(componente: Type<unknown>, saldos: Saldo[]): Promise<void> {
    tela = TestBed.createComponent(componente);
    html = tela.nativeElement;
    if (componente === FormLancamento) {
      tela.componentRef.setInput('produtoId', '1');
    }
    await tela.whenStable();
    api.expectOne('/api/estoque').flush(saldos);
    await tela.whenStable();
  }

  async function preencher(valores: Record<string, string>): Promise<void> {
    for (const [id, valor] of Object.entries(valores)) {
      const campo = html.querySelector<HTMLInputElement>(`#${id}`)!;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    }
    await tela.whenStable();
  }

  async function escolher(titulo: string): Promise<void> {
    [...html.querySelectorAll<HTMLLabelElement>('.escolha')]
      .find((x) => x.textContent!.includes(titulo))!
      .querySelector('input')!
      .click();
    await tela.whenStable();
  }

  async function enviar(): Promise<void> {
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
    await tela.whenStable();
  }

  it('mostra o saldo, o alerta e o histórico, com filtro por produto', async () => {
    const pagina = { itens: [perda], total: 1, pagina: 1, tamanhoPagina: 20 };
    await abrir(ConsultaEstoque, [saldo]);
    historico().flush(pagina);
    await tela.whenStable();

    expect(texto()).toContain('25 rolos');
    expect(texto()).toContain('12,5 kg');
    expect(texto()).toContain('Abaixo da segurança');
    expect(texto()).toContain('−3');
    expect(texto()).toContain('Rasgou');

    const produto = html.querySelector('select')!;
    produto.value = '1';
    produto.dispatchEvent(new Event('change'));
    await tela.whenStable();
    const filtrado = historico();
    expect(filtrado.request.params.get('produtoId')).toBe('1');
    filtrado.flush(pagina);
  });

  it('sem histórico, só pede o estoque inicial', async () => {
    await abrir(FormLancamento, [{ ...saldo, quantidade: 0, possuiHistorico: false }]);
    expect(html.querySelector('.escolha')).toBeNull();

    await preencher({ quantidade: '0' });
    await enviar();
    expect(texto()).toContain('Informe a quantidade');

    await preencher({ quantidade: '50' });
    await enviar();
    const envio = api.expectOne('/api/estoque/movimentacoes');
    expect(envio.request.body).toMatchObject({
      produtoId: 1,
      tipo: 'EstoqueInicial',
      quantidade: 50,
      motivo: 'Estoque inicial',
    });
    envio.flush(perda);
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/estoque');
  });

  it('na contagem aceita zero e envia o saldo conferido; nos demais, zero não vale', async () => {
    await abrir(FormLancamento, [saldo]);
    await preencher({ quantidade: '0', motivo: 'Contagem do dia' });
    expect(texto()).toContain('O estoque ficará com 0.');

    await escolher('Perda');
    await enviar();
    expect(texto()).toContain('Informe a quantidade');

    await escolher('Contei os rolos');
    await enviar();
    const envio = api.expectOne('/api/estoque/movimentacoes');
    expect(envio.request.body).toMatchObject({
      tipo: 'Contagem',
      quantidade: 0,
      saldoConferido: 25,
    });
    envio.flush(perda);
  });

  it('não envia sem motivo nem retira mais do que existe', async () => {
    await abrir(FormLancamento, [saldo]);
    await escolher('Perda');
    await preencher({ quantidade: '26' });
    await enviar();

    expect(texto()).toContain('Só há 25 em estoque.');
    expect(texto()).toContain('Informe o motivo.');
  });

  it('repete a mesma chave ao tentar de novo, sem envio duplo', async () => {
    await abrir(FormLancamento, [saldo]);
    await escolher('Perda');
    await preencher({ quantidade: '3', motivo: 'Rasgou' });
    expect(texto()).toContain('O estoque ficará com 22.');

    await enviar();
    await enviar();
    const primeiro = api.expectOne('/api/estoque/movimentacoes');
    primeiro.error(new ProgressEvent('error'));
    await tela.whenStable();
    expect(texto()).toContain('Sem conexão');

    await enviar();
    const segundo = api.expectOne('/api/estoque/movimentacoes');
    expect(segundo.request.body).toEqual(primeiro.request.body);
    segundo.flush(perda);
  });

  it('quando o saldo mudou durante a contagem, mostra o atual e permite corrigir', async () => {
    await abrir(FormLancamento, [saldo]);
    await preencher({ quantidade: '20', motivo: 'Contagem' });
    await enviar();
    api
      .expectOne('/api/estoque/movimentacoes')
      .flush({ detail: 'O estoque mudou.' }, { status: 409, statusText: 'Conflict' });
    api.expectOne('/api/estoque').flush([{ ...saldo, quantidade: 22 }]);
    await tela.whenStable();
    expect(texto()).toContain('O estoque mudou.');
    expect(texto()).toContain('No sistema agora: 22');

    await enviar();
    const envio = api.expectOne('/api/estoque/movimentacoes');
    expect(envio.request.body).toMatchObject({ quantidade: 20, saldoConferido: 22 });
    envio.flush(perda);
  });

  it('gera chaves únicas no formato UUID', () => {
    const chaves = Array.from({ length: 50 }, novaChave);

    expect(new Set(chaves).size).toBe(50);
    expect(chaves[0]).toMatch(/^[\da-f]{8}-[\da-f]{4}-4[\da-f]{3}-[89ab][\da-f]{3}-[\da-f]{12}$/);
  });
});
