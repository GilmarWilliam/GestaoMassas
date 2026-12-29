import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';

import { Login } from './login';

describe('Login', () => {
  let tela: ComponentFixture<Login>;
  let api: HttpTestingController;

  async function abrir(voltarPara?: string): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { queryParamMap: convertToParamMap(voltarPara ? { voltarPara } : {}) },
          },
        },
      ],
    });
    tela = TestBed.createComponent(Login);
    api = TestBed.inject(HttpTestingController);
    await tela.whenStable();
    return tela.nativeElement as HTMLElement;
  }

  function enviar(html: HTMLElement, login: string, senha: string): void {
    for (const [id, valor] of [
      ['login', login],
      ['senha', senha],
    ]) {
      const campo = html.querySelector<HTMLInputElement>(`#${id}`)!;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    }
    html.querySelector('form')!.dispatchEvent(new Event('submit'));
  }

  it('não chama a API com campos vazios', async () => {
    const html = await abrir();
    enviar(html, '', '');
    await tela.whenStable();

    api.expectNone('/api/auth/login');
    expect(html.querySelector('[role=alert]')?.textContent).toContain(
      'Informe o usuário e a senha',
    );
  });

  it('mostra a mensagem da API e libera nova tentativa', async () => {
    const html = await abrir();
    enviar(html, 'maria', 'errada');
    api
      .expectOne('/api/auth/login')
      .flush(
        { detail: 'Usuário ou senha inválidos.' },
        { status: 401, statusText: 'Unauthorized' },
      );
    await tela.whenStable();

    expect(html.querySelector('[role=alert]')?.textContent).toContain(
      'Usuário ou senha inválidos.',
    );
    expect(html.querySelector('button')!.disabled).toBe(false);
  });

  it('envia uma única vez mesmo com cliques repetidos', async () => {
    const html = await abrir();
    enviar(html, 'maria', 'segredo');
    html.querySelector('form')!.dispatchEvent(new Event('submit'));

    api.expectOne('/api/auth/login');
  });

  it.each([
    ['/estoque', '/estoque'],
    ['//site-externo.com', '/'],
    ['/\\site-externo.com', '/'],
    ['https://site-externo.com', '/'],
  ])('depois de entrar, "%s" leva a "%s"', async (pedido, destino) => {
    const html = await abrir(pedido);
    const navegar = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    enviar(html, 'maria', 'segredo');
    api.expectOne('/api/auth/login').flush({ id: 1, nome: 'Maria' });

    expect(navegar).toHaveBeenCalledWith(destino);
  });
});
