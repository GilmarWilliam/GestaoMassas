import { Signal, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, debounceTime, of, switchMap } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { Filtro, NomeDoRelatorio, RelatoriosService } from './relatorios.service';

/** Refaz a consulta a cada mudança do filtro. Com filtro null, espera ele ficar válido. */
export function consultarRelatorio<T>(nome: NomeDoRelatorio, filtro: Signal<Filtro | null>) {
  const relatorios = inject(RelatoriosService);
  const dados = signal<T | null>(null);
  const erro = signal('');

  toObservable(filtro)
    .pipe(
      debounceTime(300),
      switchMap((valor) => {
        erro.set('');
        return valor
          ? relatorios.consultar<T>(nome, valor).pipe(
              catchError((falha: unknown) => {
                erro.set(mensagemDeErro(falha));
                return of(null);
              }),
            )
          : of(null);
      }),
      takeUntilDestroyed(),
    )
    .subscribe((resposta) => dados.set(resposta));

  return { dados: dados.asReadonly(), erro: erro.asReadonly() };
}
