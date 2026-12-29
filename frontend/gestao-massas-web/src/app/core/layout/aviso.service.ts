import { Injectable, signal } from '@angular/core';

/** Mensagem de sucesso exibida no topo, que continua visível ao trocar de tela. */
@Injectable({ providedIn: 'root' })
export class AvisoService {
  private readonly atual = signal('');
  private temporizador?: ReturnType<typeof setTimeout>;

  readonly mensagem = this.atual.asReadonly();

  mostrar(mensagem: string): void {
    clearTimeout(this.temporizador);
    this.atual.set(mensagem);
    this.temporizador = setTimeout(() => this.atual.set(''), 6000);
  }
}
