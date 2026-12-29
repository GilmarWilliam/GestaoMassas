import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { Paginacao } from '../../shared/paginacao';
import {
  Cobertura,
  NOMES_DOS_PLANOS,
  PlanejamentoService,
  PlanoResumo,
  StatusPlano,
} from './planejamento.service';
import { TabelaCobertura } from './tabela-cobertura';

@Component({
  selector: 'app-lista-planos',
  imports: [RouterLink, DatePipe, DecimalPipe, Paginacao, TabelaCobertura],
  templateUrl: './lista-planos.html',
})
export class ListaPlanos {
  private readonly planejamento = inject(PlanejamentoService);

  protected readonly nomes = NOMES_DOS_PLANOS;

  protected readonly filtro = signal<{ status: StatusPlano | ''; pagina: number }>({
    status: 'Confirmado',
    pagina: 1,
  });
  protected readonly planos = signal<ResultadoPaginado<PlanoResumo> | null>(null);
  protected readonly erro = signal('');
  protected readonly cobertura = signal<Cobertura[] | null>(null);
  protected readonly erroNaCobertura = signal('');

  protected readonly atrasados = computed(
    () => this.planos()?.itens.filter((x) => this.temAtraso(x)) ?? [],
  );

  constructor() {
    toObservable(this.filtro)
      .pipe(
        tap(() => this.erro.set('')),
        switchMap(({ status, pagina }) =>
          this.planejamento.listar(status, pagina).pipe(
            catchError((erro: unknown) => {
              this.erro.set(mensagemDeErro(erro));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((planos) => this.planos.set(planos));

    this.planejamento.cobertura().subscribe({
      next: (cobertura) => this.cobertura.set(cobertura),
      error: (erro: unknown) => this.erroNaCobertura.set(mensagemDeErro(erro)),
    });
  }

  protected temAtraso(plano: PlanoResumo): boolean {
    return plano.dias.some((x) => x.atrasado);
  }

  protected filtrar(status: string): void {
    this.filtro.set({ status: status as StatusPlano | '', pagina: 1 });
  }

  protected mudarPagina(pagina: number): void {
    this.filtro.update((f) => ({ ...f, pagina }));
  }
}
