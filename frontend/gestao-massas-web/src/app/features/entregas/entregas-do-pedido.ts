import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, effect, inject, input, output, signal } from '@angular/core';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { Pedido } from '../pedidos/pedidos.service';
import { Entrega, EntregasService } from './entregas.service';

/** O que já saiu do pedido, com o estorno de uma entrega registrada por engano. */
@Component({
  selector: 'app-entregas-do-pedido',
  imports: [DatePipe, DecimalPipe],
  template: `
    @if (entregas().length) {
      <section>
        <h2>Entregas</h2>
        @for (entrega of entregas(); track entrega.id) {
          <div class="cartao">
            <div class="titulo">
              <strong>{{ entrega.data | date: 'dd/MM/yyyy' }}</strong>
              @if (entrega.status === 'Estornada') {
                <span class="selo inativo">Estornada</span>
              }
            </div>
            <ul>
              @for (item of entrega.itens; track item.produtoId) {
                <li>{{ item.quantidade | number }} × {{ item.produtoNome }}</li>
              }
            </ul>
            @if (entrega.observacao) {
              <p class="observacao">{{ entrega.observacao }}</p>
            }
            @if (entrega.motivoEstorno) {
              <p class="observacao">
                Estornada em {{ entrega.estornadaEm | date: 'dd/MM/yyyy HH:mm' }}:
                {{ entrega.motivoEstorno }}
              </p>
            }

            @if (estornando() === entrega.id) {
              <form (submit)="$event.preventDefault(); estornar(entrega)">
                <p>
                  Os rolos voltam para o estoque.
                  {{
                    pedido().tipo === 'Balcao'
                      ? 'A venda será cancelada.'
                      : 'O pedido volta a ficar em aberto, com essas quantidades para entregar.'
                  }}
                </p>
                <div class="campo">
                  <label for="motivo">Motivo do estorno</label>
                  <input
                    #campo
                    id="motivo"
                    type="text"
                    maxlength="300"
                    autocomplete="off"
                    [value]="motivo()"
                    (input)="motivo.set(campo.value)"
                  />
                </div>
                @if (erro()) {
                  <p class="mensagem erro" role="alert">{{ erro() }}</p>
                }
                <div class="acoes-formulario">
                  <button type="submit" class="botao" [disabled]="enviando() || !motivo().trim()">
                    {{ enviando() ? 'Estornando…' : 'Sim, estornar' }}
                  </button>
                  <button
                    type="button"
                    class="botao secundario"
                    [disabled]="enviando()"
                    (click)="estornando.set(null)"
                  >
                    Não, manter
                  </button>
                </div>
              </form>
            } @else if (entrega.status === 'Confirmada') {
              <button
                type="button"
                class="botao secundario"
                [disabled]="enviando()"
                [attr.aria-label]="'Estornar entrega de ' + (entrega.data | date: 'dd/MM/yyyy')"
                (click)="perguntar(entrega)"
              >
                Estornar
              </button>
            }
          </div>
        }
      </section>
    } @else if (erro()) {
      <p class="mensagem erro" role="alert">{{ erro() }}</p>
    }
  `,
  styles: `
    section {
      margin: 1.25rem 0;
    }

    .cartao {
      margin-bottom: 0.75rem;
    }

    .titulo {
      margin: 0;
    }

    ul {
      margin: 0.25rem 0 0.75rem;
      padding-left: 1.25rem;
    }
  `,
})
export class EntregasDoPedido {
  private readonly servico = inject(EntregasService);
  private readonly aviso = inject(AvisoService);

  readonly pedido = input.required<Pedido>();
  readonly estornada = output();

  protected readonly entregas = signal<Entrega[]>([]);
  protected readonly estornando = signal<number | null>(null);
  protected readonly motivo = signal('');
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  constructor() {
    // O pedido muda de versão a cada entrega ou estorno.
    effect((aoLimpar) => {
      const { id, status } = this.pedido();

      if (status === 'Pendente') {
        return;
      }

      const consulta = this.servico.doPedido(id).subscribe({
        next: (entregas) => this.entregas.set(entregas),
        error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
      });
      aoLimpar(() => consulta.unsubscribe());
    });
  }

  protected perguntar(entrega: Entrega): void {
    this.erro.set('');
    this.motivo.set('');
    this.estornando.set(entrega.id);
  }

  protected estornar(entrega: Entrega): void {
    if (this.enviando() || !this.motivo().trim()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    this.servico.estornar(entrega.id, this.motivo()).subscribe({
      next: () => {
        this.aviso.mostrar('Entrega estornada. Os rolos voltaram para o estoque.');
        this.enviando.set(false);
        this.estornando.set(null);
        this.estornada.emit();
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.enviando.set(false);
      },
    });
  }
}
