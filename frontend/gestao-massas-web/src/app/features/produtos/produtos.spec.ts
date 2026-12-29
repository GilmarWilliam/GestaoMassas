import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localePt from '@angular/common/locales/pt';
import { DEFAULT_CURRENCY_CODE, LOCALE_ID, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { FormProduto } from './form-produto';
import { ListaProdutos } from './lista-produtos';
import { Produto } from './produtos.service';

registerLocaleData(localePt, 'pt-BR');

const rolo: Produto = {
  id: 3,
  nome: 'Rolo de 1 kg',
  pesoGramas: 1000,
  precoVenda: 1234.5,
  estoqueSeguranca: 20,
  ativo: true,
};

describe('Produtos', () => {
  let api: HttpTestingController;
  let html: HTMLElement;
  let tela: ComponentFixture<unknown>;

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

  const enviar = () => html.querySelector('form')!.dispatchEvent(new Event('submit'));

  it('lista com peso, preço e quantidade no formato brasileiro', async () => {
    await abrir(ListaProdutos);
    api.expectOne('/api/produtos').flush([rolo]);
    await tela.whenStable();

    const linha = html.querySelector('tbody')!.textContent!.replace(/\s+/g, ' ');
    expect(linha).toContain('1 kg');
    expect(linha).toContain('R$ 1.234,50');
    expect(linha).toContain('20 rolos');
  });

  it('orienta quando ainda não há produtos', async () => {
    await abrir(ListaProdutos);
    api.expectOne('/api/produtos').flush([]);
    await tela.whenStable();

    expect(html.textContent).toContain('Nenhum produto cadastrado');
  });

  it('não envia o formulário vazio e aponta cada campo', async () => {
    await abrir(FormProduto);
    enviar();
    await tela.whenStable();

    expect(html.querySelectorAll('[aria-invalid=true]').length).toBe(4);
  });

  it('cadastra convertendo os números digitados', async () => {
    await abrir(FormProduto);
    preencher({ nome: 'Rolo', peso: '1.000', preco: '12,50', estoqueSeguranca: '0' });
    await tela.whenStable();
    expect(html.querySelector('#ajuda-peso')?.textContent).toContain('1 kg');

    enviar();
    enviar();
    const envio = api.expectOne('/api/produtos');
    expect(envio.request.body).toEqual({
      nome: 'Rolo',
      pesoGramas: 1000,
      precoVenda: 12.5,
      estoqueSeguranca: 0,
    });
    envio.flush(rolo);
    expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/produtos');
  });

  it('abre para edição e salva sem alterar os valores', async () => {
    await abrir(FormProduto, '3');
    api.expectOne('/api/produtos/3').flush(rolo);
    await tela.whenStable();
    expect(html.querySelector<HTMLInputElement>('#preco')!.value).toBe('1.234,50');

    enviar();
    const envio = api.expectOne('/api/produtos/3');
    const { id, ...dados } = rolo;
    expect(id).toBe(3);
    expect(envio.request.method).toBe('PUT');
    expect(envio.request.body).toEqual(dados);
    envio.flush(rolo);
  });

  it('mostra a recusa por nome repetido e mantém o que foi digitado', async () => {
    await abrir(FormProduto);
    preencher({ nome: 'Rolo', peso: '500', preco: '7,90', estoqueSeguranca: '30' });
    enviar();
    api
      .expectOne('/api/produtos')
      .flush(
        { detail: 'Já existe um produto com esse nome.' },
        { status: 409, statusText: 'Conflict' },
      );
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')?.textContent).toContain('Já existe um produto');
    expect(html.querySelector<HTMLInputElement>('#preco')!.value).toBe('7,90');
    expect(html.querySelector<HTMLButtonElement>('[type=submit]')!.disabled).toBe(false);
  });
});
