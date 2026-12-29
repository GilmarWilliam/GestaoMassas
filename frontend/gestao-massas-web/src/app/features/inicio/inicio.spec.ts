import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { LOCALE_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { Dashboard } from './dashboard.service';
import { Inicio } from './inicio';

registerLocaleData(localePt, 'pt-BR');

const saldo = { pesoGramas: 500, produtoAtivo: true, estoqueSeguranca: 30, possuiHistorico: true };
const meio = { produtoId: 1, produtoNome: 'Rolo 500 g', quantidade: 70 };

const vazio: Dashboard = {
  pendentes: 0,
  confirmados: 0,
  aguardandoEntrega: 0,
  necessidadeAte: '2026-12-24',
  necessidade: [],
  necessidadeGramas: 0,
  estoque: [],
  proximasEntregas: [],
  producoesRecentes: [],
};
const cheio: Dashboard = {
  pendentes: 2,
  confirmados: 1,
  aguardandoEntrega: 6,
  necessidadeAte: '2027-01-05',
  necessidade: [meio],
  necessidadeGramas: 35_000,
  estoque: [
    { ...saldo, produtoId: 1, produtoNome: 'Rolo 500 g', quantidade: 12, abaixoDaSeguranca: true },
    { ...saldo, produtoId: 2, produtoNome: 'Rolo 1 kg', quantidade: 45, abaixoDaSeguranca: false },
  ],
  proximasEntregas: [
    {
      pedidoId: 5,
      clienteNome: 'Maria',
      dataEntrega: '2026-12-23',
      atrasada: true,
      status: 'Pronto',
      itens: [meio],
    },
  ],
  producoesRecentes: [{ id: 3, data: '2026-12-22', itens: [{ ...meio, quantidade: 128 }] }],
};

describe('Início', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<Inicio>;

  const texto = () => html.textContent!.replace(/\s+/g, ' ');
  const links = () => [...html.querySelectorAll('a')].map((a) => a.getAttribute('href'));

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'pt-BR' },
      ],
    });
    api = TestBed.inject(HttpTestingController);
    tela = TestBed.createComponent(Inicio);
    html = tela.nativeElement;
    await tela.whenStable();
  });

  afterEach(() => api.verify());

  async function responder(painel: Dashboard): Promise<void> {
    api.expectOne('/api/dashboard').flush(painel);
    await tela.whenStable();
  }

  it('destaca o que precisa de atenção e leva à tela certa', async () => {
    await responder(cheio);

    expect(texto()).toContain('Falta planejar 35 kg de massa');
    expect(texto()).toContain('até 05/01/2027');
    expect(texto()).toContain('Abaixo da segurança, que é 30');
    expect(texto()).toContain('Atrasada');
    expect(texto()).toContain('128 × Rolo 500 g');
    expect(html.querySelectorAll('.numero.atencao').length).toBe(2);
    expect(links()).toContain('/pedidos?situacao=pendentes');
    expect(links()).toContain('/planejamento/novo?ate=2027-01-05');
    expect(texto()).toContain('Ver todas as 6 entregas');
  });

  it('fica sem destaques quando está tudo em dia', async () => {
    await responder(vazio);

    expect(html.querySelector('.atencao')).toBeNull();
    expect(texto()).toContain('Nenhum pedido confirmado precisa de produção.');
    expect(texto()).toContain('Nenhum pedido aguardando entrega.');
    expect(texto()).toContain('Nenhuma produção registrada.');
  });

  it('permite tentar de novo depois de uma falha', async () => {
    api.expectOne('/api/dashboard').flush(null, { status: 500, statusText: 'Erro' });
    await tela.whenStable();
    expect(html.querySelector('.mensagem.erro')).not.toBeNull();

    html.querySelector('button')!.click();
    await responder(vazio);
    expect(html.querySelector('.mensagem.erro')).toBeNull();
  });
});
