import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { Paginacao } from '../../shared/paginacao';
import { PedidosCobertos } from './pedidos-cobertos';
import { ProducaoResumo, ProducaoService } from './producao.service';

@Component({
  selector: 'app-lista-producoes',
  imports: [RouterLink, DatePipe, DecimalPipe, Paginacao, PedidosCobertos],
  template: `
    <div class="titulo">
      <h1>Produção</h1>
      <a class="botao" routerLink="/producao/nova">Registrar produção</a>
    </div>

    <app-pedidos-cobertos />

    <section>
      <h2>Produções registradas</h2>
      @if (erro()) {
        <p class="mensagem erro" role="alert">{{ erro() }}</p>
        <button type="button" class="botao secundario" (click)="carregar(1)">
          Tentar novamente
        </button>
      } @else if (producoes(); as r) {
        @if (r.itens.length) {
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Data</th>
                <th scope="col">Produção</th>
                <th scope="col">Plano</th>
                <th scope="col">Situação</th>
                <th scope="col"><span class="so-leitor">Ações</span></th>
              </tr>
            </thead>
            <tbody>
              @for (producao of r.itens; track producao.id) {
                <tr>
                  <td class="principal">{{ producao.data | date: "dd/MM/yyyy '('EEE')'" }}</td>
                  <td data-rotulo="Produção">
                    @for (item of producao.itens; track item.produtoId) {
                      <div>{{ item.quantidade | number }} × {{ item.produtoNome }}</div>
                    }
                  </td>
                  <td data-rotulo="Plano">
                    {{
                      producao.planejamentoId ? 'Nº ' + producao.planejamentoId : 'Fora do plano'
                    }}
                  </td>
                  <td data-rotulo="Situação">
                    @if (producao.status === 'Estornada') {
                      <span class="selo inativo">Estornada</span>
                    } @else {
                      <span class="selo">Registrada</span>
                    }
                  </td>
                  <td class="acoes">
                    <a
                      class="botao secundario"
                      [routerLink]="['/producao', producao.id]"
                      [attr.aria-label]="
                        'Abrir produção de ' + (producao.data | date: 'dd/MM/yyyy')
                      "
                      >Abrir</a
                    >
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <app-paginacao
            [pagina]="r.pagina"
            [tamanhoPagina]="r.tamanhoPagina"
            [total]="r.total"
            (mudar)="carregar($event)"
          />
        } @else {
          <p>Nenhuma produção registrada.</p>
        }
      } @else {
        <p>Carregando…</p>
      }
    </section>
  `,
})
export class ListaProducoes implements OnInit {
  private readonly producao = inject(ProducaoService);

  protected readonly producoes = signal<ResultadoPaginado<ProducaoResumo> | null>(null);
  protected readonly erro = signal('');

  ngOnInit(): void {
    this.carregar(1);
  }

  protected carregar(pagina: number): void {
    this.erro.set('');
    this.producao.listar(pagina).subscribe({
      next: (producoes) => this.producoes.set(producoes),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
