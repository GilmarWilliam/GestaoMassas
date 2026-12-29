import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { mensagemDeErro } from '../http/mensagem-de-erro';
import { AvisoService } from './aviso.service';

/** Cabeçalho, menu e mensagens comuns a todas as telas internas. */
@Component({
  selector: 'app-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './layout.html',
  styleUrl: './layout.scss',
})
export class Layout {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly aviso = inject(AvisoService).mensagem;
  protected readonly erro = signal('');

  protected sair(): void {
    this.auth.sair().subscribe({
      next: () => void this.router.navigateByUrl('/login'),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
