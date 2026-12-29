import { Component, computed, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of, switchMap, timer } from 'rxjs';

import { AvisosDaAvaliacao } from '../planejamento/avisos-da-avaliacao';
import { PedidoAfetado } from '../planejamento/planejamento.service';
import { EntregasService, Saida } from './entregas.service';

/** Avisa, sem impedir, quais pedidos contavam com os rolos que vão sair do estoque. */
@Component({
  selector: 'app-aviso-de-saida',
  imports: [AvisosDaAvaliacao],
  template: `
    <div aria-live="polite">
      @if (!avaliando() && resultado().pedidos.length) {
        <app-avisos-da-avaliacao [avaliacao]="{ pedidos: resultado().pedidos, sobras: [] }" />
        <p>
          Outros pedidos contavam com esses rolos. Você pode continuar, mas confira o planejamento
          depois.
        </p>
      }
    </div>
  `,
})
export class AvisoDeSaida {
  private readonly entregas = inject(EntregasService);

  readonly saida = input.required<Saida>();

  /** Comparar o texto evita perguntar de novo quando nada mudou. */
  private readonly texto = computed(() => JSON.stringify(this.saida()));

  protected readonly resultado = toSignal(
    toObservable(this.texto).pipe(
      switchMap((texto) =>
        timer(300).pipe(
          switchMap(() => this.avaliar(JSON.parse(texto) as Saida)),
          map((pedidos) => ({ texto, pedidos })),
        ),
      ),
    ),
    { initialValue: { texto: '', pedidos: [] } },
  );

  /** O aviso ainda não corresponde ao que está na tela. */
  readonly avaliando = computed(() => this.resultado().texto !== this.texto());

  private avaliar(saida: Saida) {
    return saida.itens.length
      ? // Sem a avaliação, a tela só deixa de avisar. A API valida tudo ao registrar.
        this.entregas.avaliar(saida).pipe(catchError(() => of<PedidoAfetado[]>([])))
      : of([]);
  }
}
