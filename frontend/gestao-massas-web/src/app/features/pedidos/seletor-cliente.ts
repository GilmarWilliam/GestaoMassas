import { Component, inject, model, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { Cliente, ClientesService } from '../clientes/clientes.service';

/** Pesquisa e escolhe um cliente ativo. */
@Component({
  selector: 'app-seletor-cliente',
  imports: [RouterLink],
  template: `
    @if (cliente(); as escolhido) {
      <span class="rotulo">Cliente</span>
      <div class="escolhido">
        <strong>{{ escolhido.nome }}</strong>
        <button type="button" class="botao secundario" (click)="cliente.set(null)">Trocar</button>
      </div>
    } @else {
      <label for="cliente">Cliente</label>
      <input
        #campo
        id="cliente"
        type="search"
        placeholder="Digite o nome ou o telefone"
        autocomplete="off"
        (input)="pesquisa.next(campo.value)"
        (keydown.enter)="$event.preventDefault()"
      />
      <div aria-live="polite">
        @if (erro()) {
          <p class="erro-campo">{{ erro() }}</p>
        }
        @if (encontrados(); as lista) {
          @for (opcao of lista; track opcao.id) {
            <button type="button" class="opcao-cliente" (click)="escolher(opcao)">
              {{ opcao.nome }}
              @if (opcao.telefone) {
                <small>{{ opcao.telefone }}</small>
              }
            </button>
          } @empty {
            <p class="ajuda">
              Nenhum cliente ativo encontrado. <a routerLink="/clientes/novo">Cadastrar cliente</a>
            </p>
          }
        }
      </div>
    }
  `,
  styles: `
    .rotulo {
      font-weight: 600;
    }

    .escolhido {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      overflow-wrap: anywhere;
    }

    .opcao-cliente {
      display: block;
      width: 100%;
      min-height: 2.75rem;
      margin-top: 0.25rem;
      padding: 0.5rem 0.75rem;
      border: 1px solid var(--cor-borda);
      border-radius: 6px;
      background: var(--cor-fundo);
      color: inherit;
      text-align: left;
      cursor: pointer;
    }

    small {
      display: block;
      color: var(--cor-texto-suave);
    }
  `,
})
export class SeletorCliente {
  private readonly clientes = inject(ClientesService);

  readonly cliente = model<{ id: number; nome: string } | null>(null);

  protected readonly pesquisa = new Subject<string>();
  protected readonly encontrados = signal<Cliente[] | null>(null);
  protected readonly erro = signal('');

  constructor() {
    this.pesquisa
      .pipe(
        debounceTime(300),
        switchMap((pesquisa) => {
          this.erro.set('');
          return pesquisa.trim()
            ? this.clientes.listar({ pesquisa, situacao: 'ativos', pagina: 1 }).pipe(
                catchError((erro: unknown) => {
                  this.erro.set(mensagemDeErro(erro));
                  return of(null);
                }),
              )
            : of(null);
        }),
        takeUntilDestroyed(),
      )
      .subscribe((resultado) => this.encontrados.set(resultado?.itens ?? null));
  }

  protected escolher(cliente: Cliente): void {
    this.cliente.set({ id: cliente.id, nome: cliente.nome });
    this.encontrados.set(null);
  }
}
