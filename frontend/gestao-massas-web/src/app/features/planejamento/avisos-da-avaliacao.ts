import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';

import { Avaliacao } from './planejamento.service';

/** Pedidos que atrasam ou ficam sem cobertura e quanto do estoque de segurança é atingido. */
@Component({
  selector: 'app-avisos-da-avaliacao',
  imports: [DatePipe, DecimalPipe],
  template: `
    @if (avaliacao().pedidos.length) {
      <div class="mensagem atencao">
        <strong>Pedidos afetados:</strong>
        <ul>
          @for (pedido of avaliacao().pedidos; track $index) {
            <li>
              {{ pedido.clienteNome }}, entrega em {{ pedido.dataEntrega | date: 'dd/MM' }}:
              {{ pedido.produtoNome }}
              @if (pedido.falta) {
                fica com <strong>{{ pedido.falta | number }} sem produção</strong
                >{{ pedido.diasDeAtraso ? ', e' : '.' }}
              }
              @if (pedido.diasDeAtraso) {
                atrasa
                <strong
                  >{{ pedido.diasDeAtraso }}
                  {{ pedido.diasDeAtraso === 1 ? 'dia' : 'dias' }}</strong
                >.
              }
            </li>
          }
        </ul>
      </div>
    } @else {
      <p class="mensagem sucesso">{{ semAfetados() }}</p>
    }

    @if (comSeguranca().length) {
      <div class="mensagem" [class.atencao]="abaixo()" [class.sucesso]="!abaixo()">
        <strong>Estoque de segurança depois de atender os pedidos:</strong>
        <ul>
          @for (item of comSeguranca(); track item.produtoId) {
            <li>
              {{ item.produtoNome }}: {{ item.sobra | number }} de
              {{ item.estoqueSeguranca | number }}
              {{ item.sobra >= item.estoqueSeguranca ? '(meta atingida)' : '(abaixo da meta)' }}
            </li>
          }
        </ul>
      </div>
    }

    @if (semSeguranca().length) {
      <div class="mensagem">
        <strong>Rolos que sobram no estoque depois de atender os pedidos:</strong>
        <ul>
          @for (item of semSeguranca(); track item.produtoId) {
            <li>{{ item.produtoNome }}: {{ item.sobra | number }}</li>
          }
        </ul>
      </div>
    }
  `,
  styles: `
    ul {
      margin: 0.25rem 0 0;
      padding-left: 1.25rem;
    }
  `,
})
export class AvisosDaAvaliacao {
  readonly avaliacao = input.required<Avaliacao>();
  readonly semAfetados = input('Todos os pedidos ficam prontos no prazo.');

  protected readonly comSeguranca = computed(() =>
    this.avaliacao().sobras.filter((x) => x.estoqueSeguranca > 0),
  );
  protected readonly semSeguranca = computed(() =>
    this.avaliacao().sobras.filter((x) => !x.estoqueSeguranca && x.sobra > 0),
  );
  protected readonly abaixo = computed(() =>
    this.comSeguranca().some((x) => x.sobra < x.estoqueSeguranca),
  );
}
