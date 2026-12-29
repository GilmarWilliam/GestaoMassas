import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, map, of, tap } from 'rxjs';

export interface UsuarioLogado {
  id: number;
  nome: string;
}

/**
 * A sessão fica em um cookie que o JavaScript não consegue ler.
 * Por isso, quem está logado é sempre informado pelo servidor.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly usuarioAtual = signal<UsuarioLogado | null>(null);

  readonly usuario = this.usuarioAtual.asReadonly();
  readonly autenticado = computed(() => this.usuarioAtual() !== null);

  /** Executado ao abrir o sistema, antes da primeira tela. */
  recuperarSessao(): Observable<void> {
    return this.http.get<UsuarioLogado>('/api/auth/eu').pipe(
      tap((usuario) => this.usuarioAtual.set(usuario)),
      catchError(() => of(null)),
      map(() => undefined),
    );
  }

  entrar(login: string, senha: string): Observable<UsuarioLogado> {
    return this.http
      .post<UsuarioLogado>('/api/auth/login', { login, senha })
      .pipe(tap((usuario) => this.usuarioAtual.set(usuario)));
  }

  sair(): Observable<void> {
    return this.http.post<void>('/api/auth/logout', null).pipe(tap(() => this.limparSessao()));
  }

  limparSessao(): void {
    this.usuarioAtual.set(null);
  }
}
