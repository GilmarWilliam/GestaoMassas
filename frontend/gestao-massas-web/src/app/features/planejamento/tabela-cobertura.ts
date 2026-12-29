import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Cobertura, SituacaoDaCobertura } from './planejamento.service';

/** De onde sai cada produto pedido, por data de entrega. */
@Component({
  selector: 'app-tabela-cobertura',
  imports: [RouterLink, DatePipe, DecimalPipe],
  template: `
    <table class="tabela">
      <thead>
        <tr>
          <th scope="col">Pedido</th>
          <th scope="col">Entrega</th>
          <th scope="col">Produto</th>
          <th scope="col">Situação</th>
        </tr>
      </thead>
      <tbody>
        @for (item of itens(); track item.pedidoId + '-' + item.produtoId) {
          <tr>
            <td class="principal">
              <a [routerLink]="['/pedidos', item.pedidoId]">{{ item.clienteNome }}</a>
            </td>
            <td class="sem-quebra" data-rotulo="Entrega">
              {{ item.dataEntrega | date: 'dd/MM/yyyy' }}
            </td>
            <td data-rotulo="Produto">{{ item.saldo | number }} × {{ item.produtoNome }}</td>
            <td data-rotulo="Situação">
              <span
                class="selo"
                [class.pendente]="item.situacao === 'CobertoComAtraso'"
                [class.critico]="item.falta > 0"
                >{{ situacoes[item.situacao] }}</span
              >
              <div class="ajuda">
                @if (item.doEstoque) {
                  {{ item.doEstoque | number }} do estoque.
                }
                @if (item.daProducao) {
                  {{ item.daProducao | number }} da produção até
                  {{ item.ultimaProducao | date: 'dd/MM' }}.
                }
                @if (item.falta) {
                  Faltam {{ item.falta | number }}.
                }
              </div>
            </td>
          </tr>
        }
      </tbody>
    </table>
  `,
  styles: `
    :host {
      display: block;
      margin-top: 0.75rem;
    }
  `,
})
export class TabelaCobertura {
  readonly itens = input.required<Cobertura[]>();

  protected readonly situacoes: Record<SituacaoDaCobertura, string> = {
    CobertoPeloEstoque: 'Pronto no estoque',
    CobertoPelaProducao: 'Na produção planejada',
    CobertoComAtraso: 'Vai atrasar',
    Parcial: 'Falta uma parte',
    SemCobertura: 'Falta produzir',
  };
}
