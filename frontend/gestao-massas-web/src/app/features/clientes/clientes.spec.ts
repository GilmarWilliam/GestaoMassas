import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { AvisoService } from '../../core/layout/aviso.service';
import { Cliente } from './clientes.service';
import { FormCliente } from './form-cliente';
import { ListaClientes } from './lista-clientes';

const maria: Cliente = {
  id: 7,
  nome: 'Maria',
  telefone: '(19) 99999-1234',
  endereco: null,
  observacoes: null,
  ativo: true,
};

describe('Clientes', () => {
  let api: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(HttpTestingController);
  });

  afterEach(() => api.verify());

  function digitar(html: HTMLElement, id: string, valor: string): void {
    const campo = html.querySelector<HTMLInputElement>(`#${id}`)!;
    campo.value = valor;
    campo.dispatchEvent(new Event('input'));
  }

  describe('lista', () => {
    let tela: ComponentFixture<ListaClientes>;
    let html: HTMLElement;

    const esperar = (ms: number) => new Promise((ok) => setTimeout(ok, ms));
    const pedido = () => api.expectOne((r) => r.url === '/api/clientes');

    beforeEach(async () => {
      tela = TestBed.createComponent(ListaClientes);
      html = tela.nativeElement;
      await tela.whenStable();
      await esperar(10);
    });

    async function responder(itens: Cliente[], total = itens.length): Promise<void> {
      pedido().flush({ itens, total, pagina: 1, tamanhoPagina: 20 });
      await tela.whenStable();
    }

    it('abre mostrando os ativos', async () => {
      const inicial = pedido();
      expect(inicial.request.params.get('ativo')).toBe('true');
      inicial.flush({ itens: [maria], total: 1, pagina: 1, tamanhoPagina: 20 });
      await tela.whenStable();

      expect(html.querySelector('tbody')?.textContent).toContain('Maria');
      expect(html.textContent).toContain('1 cliente encontrado');
    });

    it('pesquisa uma única vez depois de terminar a digitação', async () => {
      await responder([maria]);
      for (const texto of ['j', 'jo', 'joa']) {
        digitar(html, 'pesquisa', texto);
        await tela.whenStable();
      }
      await esperar(350);

      const busca = pedido();
      expect(busca.request.params.get('pesquisa')).toBe('joa');
      busca.flush({ itens: [], total: 0, pagina: 1, tamanhoPagina: 20 });
      await tela.whenStable();
      expect(html.textContent).toContain('0 clientes encontrados');
    });

    it('volta à primeira página ao mudar o filtro', async () => {
      await responder([maria], 45);
      expect(html.textContent).toContain('Página 1 de 3');

      [...html.querySelectorAll('button')].find((b) => b.textContent?.includes('Próxima'))!.click();
      await tela.whenStable();
      await esperar(10);
      const segunda = pedido();
      expect(segunda.request.params.get('pagina')).toBe('2');
      segunda.flush({ itens: [maria], total: 45, pagina: 2, tamanhoPagina: 20 });
      await tela.whenStable();

      const situacao = html.querySelector('select')!;
      situacao.value = 'todos';
      situacao.dispatchEvent(new Event('change'));
      await tela.whenStable();
      await esperar(10);
      const todos = pedido();
      expect(todos.request.params.get('pagina')).toBe('1');
      expect(todos.request.params.has('ativo')).toBe(false);
      todos.flush({ itens: [], total: 0, pagina: 1, tamanhoPagina: 20 });
    });

    it('permite tentar de novo depois de uma falha', async () => {
      pedido().error(new ProgressEvent('error'));
      await tela.whenStable();
      expect(html.querySelector('[role=alert]')?.textContent).toContain('Sem conexão');

      html.querySelector<HTMLButtonElement>('button')!.click();
      await tela.whenStable();
      await esperar(10);
      await responder([maria]);
      expect(html.querySelector('[role=alert]')).toBeNull();
      expect(html.querySelector('tbody')?.textContent).toContain('Maria');
    });
  });

  describe('formulário', () => {
    let tela: ComponentFixture<FormCliente>;
    let html: HTMLElement;

    async function abrir(id?: string): Promise<void> {
      vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
      tela = TestBed.createComponent(FormCliente);
      html = tela.nativeElement;
      if (id) {
        tela.componentRef.setInput('id', id);
      }
      await tela.whenStable();
    }

    const enviar = () => html.querySelector('form')!.dispatchEvent(new Event('submit'));

    it('exige o nome', async () => {
      await abrir();
      digitar(html, 'nome', '   ');
      enviar();
      await tela.whenStable();

      api.expectNone('/api/clientes');
      expect(html.querySelector('#erro-nome')?.textContent).toContain('Informe o nome do cliente.');
    });

    it('cadastra uma única vez mesmo com cliques repetidos e avisa', async () => {
      await abrir();
      digitar(html, 'nome', 'Maria');
      enviar();
      enviar();
      const envio = api.expectOne('/api/clientes');
      expect(envio.request.method).toBe('POST');
      envio.flush(maria);

      expect(TestBed.inject(AvisoService).mensagem()).toContain('Maria');
      expect(TestBed.inject(Router).navigateByUrl).toHaveBeenCalledWith('/clientes');
    });

    it('edita os dados e a situação', async () => {
      await abrir('7');
      api.expectOne('/api/clientes/7').flush(maria);
      await tela.whenStable();
      expect(html.querySelector<HTMLInputElement>('#telefone')!.value).toBe('(19) 99999-1234');

      html.querySelector<HTMLInputElement>('[type=checkbox]')!.click();
      enviar();
      const envio = api.expectOne('/api/clientes/7');
      expect(envio.request.method).toBe('PUT');
      expect(envio.request.body).toMatchObject({ nome: 'Maria', ativo: false });
      envio.flush({ ...maria, ativo: false });
    });

    it('mantém o que foi digitado quando a API recusa', async () => {
      await abrir();
      digitar(html, 'nome', 'Maria');
      enviar();
      api
        .expectOne('/api/clientes')
        .flush(
          { errors: { Nome: ['Nome recusado.'] } },
          { status: 400, statusText: 'Bad Request' },
        );
      await tela.whenStable();

      expect(html.querySelector('[role=alert]')?.textContent).toContain('Nome recusado.');
      expect(html.querySelector<HTMLInputElement>('#nome')!.value).toBe('Maria');
      expect(html.querySelector<HTMLButtonElement>('[type=submit]')!.disabled).toBe(false);
    });

    it('informa quando o cliente não existe', async () => {
      await abrir('99');
      api
        .expectOne('/api/clientes/99')
        .flush({ detail: 'Cliente não encontrado.' }, { status: 404, statusText: 'Not Found' });
      await tela.whenStable();

      expect(html.querySelector('[role=alert]')?.textContent).toContain('Cliente não encontrado.');
      expect(html.querySelector('form')).toBeNull();
    });
  });
});
