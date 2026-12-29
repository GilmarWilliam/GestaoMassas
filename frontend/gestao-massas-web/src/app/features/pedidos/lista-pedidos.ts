import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, debounce, of, switchMap, tap, timer } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { Paginacao } from '../../shared/paginacao';
import {
  FiltroPedidos,
  NOMES_DOS_STATUS,
  Pedido,
  PedidosService,
  StatusPedido,
  entregaParcial,
} from './pedidos.service';

const SITUACOES: Record<string, StatusPedido[]> = {
  abertos: ['Pendente', 'Confirmado', 'EmProducao', 'Pronto'],
  pendentes: ['Pendente'],
  confirmados: ['Confirmado'],
  producao: ['EmProducao'],
  prontos: ['Pronto'],
  aguardando: ['Confirmado', 'EmProducao', 'Pronto'],
  concluidos: ['Entregue', 'Encerrado'],
  cancelados: ['Cancelado'],
  todos: [],
};

@Component({
  selector: 'app-lista-pedidos',
  imports: [RouterLink, Paginacao, CurrencyPipe, DatePipe, DecimalPipe],
  templateUrl: './lista-pedidos.html',
})
export class ListaPedidos {
  private readonly pedidos = inject(PedidosService);
  private digitando = false;

  /** Vem no endereço quando a lista é aberta por um atalho do início. */
  readonly situacao = input('abertos', {
    transform: (valor: string | undefined) => (valor && valor in SITUACOES ? valor : 'abertos'),
  });

  protected readonly nomes = NOMES_DOS_STATUS;
  protected readonly entregaParcial = entregaParcial;

  protected readonly filtro = signal<FiltroPedidos>({
    cliente: '',
    status: SITUACOES['abertos'],
    entregaDe: '',
    entregaAte: '',
    pagina: 1,
  });
  protected readonly resultado = signal<ResultadoPaginado<Pedido> | null>(null);
  protected readonly carregando = signal(true);
  protected readonly erro = signal('');

  constructor() {
    effect(() => this.filtrarSituacao(this.situacao()));

    toObservable(this.filtro)
      .pipe(
        // Só a digitação espera; os demais filtros são imediatos.
        debounce(() => timer(this.digitando ? 300 : 0)),
        tap(() => {
          this.digitando = false;
          this.carregando.set(true);
          this.erro.set('');
        }),
        switchMap((filtro) =>
          this.pedidos.listar(filtro).pipe(
            catchError((erro: unknown) => {
              this.erro.set(mensagemDeErro(erro));
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((resultado) => {
        this.resultado.set(resultado);
        this.carregando.set(false);
      });
  }

  protected pesquisar(cliente: string): void {
    this.digitando = true;
    this.filtrar({ cliente });
  }

  protected filtrarSituacao(situacao: string): void {
    this.filtrar({ status: SITUACOES[situacao] });
  }

  protected filtrar(mudanca: Partial<FiltroPedidos>): void {
    this.filtro.update((f) => ({ ...f, pagina: 1, ...mudanca }));
  }
}
