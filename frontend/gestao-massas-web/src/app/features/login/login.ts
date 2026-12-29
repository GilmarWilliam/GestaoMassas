import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';

import { AuthService } from '../../core/auth/auth.service';
import { mensagemDeErro } from '../../core/http/mensagem-de-erro';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);

  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected readonly form = inject(NonNullableFormBuilder).group({
    login: ['', Validators.required],
    senha: ['', Validators.required],
  });

  protected entrar(): void {
    if (this.enviando()) {
      return;
    }

    if (this.form.invalid) {
      this.erro.set('Informe o usuário e a senha.');
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    const { login, senha } = this.form.getRawValue();

    this.auth.entrar(login, senha).subscribe({
      next: () => void this.router.navigateByUrl(this.destino()),
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.enviando.set(false);
      },
    });
  }

  /** Aceita somente caminhos internos, para que um link não leve a outro site. */
  private destino(): string {
    const caminho = this.rota.snapshot.queryParamMap.get('voltarPara') ?? '/';
    return /^\/(?![/\\])/.test(caminho) ? caminho : '/';
  }
}
