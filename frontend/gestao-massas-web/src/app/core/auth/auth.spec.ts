import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { authGuard } from './auth.guard';
import { AuthService } from './auth.service';
import { sessaoInterceptor } from './sessao.interceptor';

@Component({ template: '' })
class PaginaVazia {}

describe('Autenticação', () => {
  let auth: AuthService;
  let api: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([sessaoInterceptor])),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: PaginaVazia },
          { path: 'protegida', component: PaginaVazia, canActivate: [authGuard] },
        ]),
      ],
    });
    auth = TestBed.inject(AuthService);
    api = TestBed.inject(HttpTestingController);
  });

  afterEach(() => api.verify());

  function entrar(): void {
    auth.entrar('maria', 'segredo').subscribe();
    api.expectOne('/api/auth/login').flush({ id: 1, nome: 'Maria' });
  }

  it('recupera a sessão existente ao abrir o sistema', () => {
    auth.recuperarSessao().subscribe();
    api.expectOne('/api/auth/eu').flush({ id: 1, nome: 'Maria' });

    expect(auth.usuario()?.nome).toBe('Maria');
  });

  it('abre o sistema deslogado quando não há sessão', () => {
    let concluiu = false;
    auth.recuperarSessao().subscribe({ complete: () => (concluiu = true) });
    api.expectOne('/api/auth/eu').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(concluiu).toBe(true);
    expect(auth.autenticado()).toBe(false);
  });

  it('encerra a sessão ao sair', () => {
    entrar();
    auth.sair().subscribe();
    api.expectOne('/api/auth/logout').flush(null);

    expect(auth.autenticado()).toBe(false);
  });

  it('leva ao login quem não entrou e guarda a página pedida', async () => {
    await RouterTestingHarness.create('/protegida');

    expect(TestBed.inject(Router).url).toBe('/login?voltarPara=%2Fprotegida');
  });

  it('volta ao login quando a sessão expira durante o uso', async () => {
    entrar();
    const tela = await RouterTestingHarness.create('/protegida');
    expect(TestBed.inject(Router).url).toBe('/protegida');

    TestBed.inject(HttpClient)
      .get('/api/qualquer')
      .subscribe({ error: () => undefined });
    api.expectOne('/api/qualquer').flush(null, { status: 401, statusText: 'Unauthorized' });
    await tela.fixture.whenStable();

    expect(auth.autenticado()).toBe(false);
    expect(TestBed.inject(Router).url).toBe('/login?voltarPara=%2Fprotegida');
  });
});
