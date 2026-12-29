import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, debounce, of, switchMap, tap, timer } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { Paginacao } from '../../shared/paginacao';
import { Cliente, ClientesService, FiltroClientes, Situacao } from './clientes.service';

@Component({
  selector: 'app-lista-clientes',
  imports: [RouterLink, Paginacao],
  templateUrl: './lista-clientes.html',
})
export class ListaClientes {
  private readonly clientes = inject(ClientesService);
  private digitando = false;

  protected readonly filtro = signal<FiltroClientes>({
    pesquisa: '',
    situacao: 'ativos',
    pagina: 1,
  });
  protected readonly resultado = signal<ResultadoPaginado<Cliente> | null>(null);
  protected readonly carregando = signal(true);
  protected readonly erro = signal('');

  constructor() {
    toObservable(this.filtro)
      .pipe(
        // Só a digitação espera; trocar de página ou situação é imediato.
        debounce(() => timer(this.digitando ? 300 : 0)),
        tap(() => {
          this.digitando = false;
          this.carregando.set(true);
          this.erro.set('');
        }),
        // Descarta a resposta de uma pesquisa anterior que chegue atrasada.
        switchMap((filtro) =>
          this.clientes.listar(filtro).pipe(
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

  protected pesquisar(pesquisa: string): void {
    this.digitando = true;
    this.filtro.update((f) => ({ ...f, pesquisa, pagina: 1 }));
  }

  protected filtrarSituacao(situacao: string): void {
    this.filtro.update((f) => ({ ...f, situacao: situacao as Situacao, pagina: 1 }));
  }

  protected irPara(pagina: number): void {
    this.filtro.update((f) => ({ ...f, pagina }));
  }

  protected recarregar(): void {
    this.filtro.update((f) => ({ ...f }));
  }
}
