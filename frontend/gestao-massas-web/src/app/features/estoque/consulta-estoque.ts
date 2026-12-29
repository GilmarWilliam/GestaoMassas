import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { PesoPipe } from '../../shared/numeros';
import { Paginacao } from '../../shared/paginacao';
import { EstoqueService, Movimentacao, NOMES_DAS_ORIGENS, Saldo } from './estoque.service';

/** Saldo atual de cada produto e o histórico do que entrou e saiu. */
@Component({
  selector: 'app-consulta-estoque',
  imports: [RouterLink, DatePipe, DecimalPipe, PesoPipe, Paginacao],
  templateUrl: './consulta-estoque.html',
})
export class ConsultaEstoque implements OnInit {
  private readonly estoque = inject(EstoqueService);

  protected readonly origens = NOMES_DAS_ORIGENS;

  protected readonly saldos = signal<Saldo[] | null>(null);
  protected readonly erro = signal('');

  protected readonly filtro = signal<{ pagina: number; produtoId?: number }>({ pagina: 1 });
  protected readonly historico = signal<ResultadoPaginado<Movimentacao> | null>(null);
  protected readonly erroNoHistorico = signal('');

  constructor() {
    toObservable(this.filtro)
      .pipe(
        tap(() => this.erroNoHistorico.set('')),
        switchMap(({ pagina, produtoId }) =>
          this.estoque.movimentacoes(pagina, produtoId).pipe(
            catchError((erro: unknown) => {
              this.erroNoHistorico.set(mensagemDeErro(erro));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((historico) => this.historico.set(historico));
  }

  ngOnInit(): void {
    this.carregarSaldos();
  }

  protected carregarSaldos(): void {
    this.erro.set('');
    this.estoque.saldos().subscribe({
      next: (saldos) => this.saldos.set(saldos),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected filtrarProduto(id: string): void {
    this.filtro.set({ pagina: 1, produtoId: id ? Number(id) : undefined });
  }

  protected mudarPagina(pagina: number): void {
    this.filtro.update((f) => ({ ...f, pagina }));
  }
}
