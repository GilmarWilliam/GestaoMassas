import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { NOMES_DOS_STATUS, StatusPedido } from '../pedidos/pedidos.service';
import { consultarRelatorio } from './consulta';
import { MolduraRelatorio } from './moldura-relatorio';
import { CampoPeriodo, erroNoPeriodo, mesAtual } from './periodo';
import { DadosPedidos, Filtro } from './relatorios.service';

@Component({
  selector: 'app-relatorio-pedidos',
  imports: [RouterLink, CurrencyPipe, DatePipe, DecimalPipe, MolduraRelatorio, CampoPeriodo],
  template: `
    <app-moldura-relatorio
      nome="pedidos"
      titulo="Relatório de pedidos"
      [filtro]="filtro()"
      [descricao]="descricao()"
      [carregado]="!!consulta.dados()"
      [erro]="consulta.erro()"
    >
      <ng-container filtros>
        <app-periodo [(periodo)]="periodo" />
        <div class="campo">
          <label for="por">Período por</label>
          <select #campoPor id="por" (change)="por.set(campoPor.value)">
            <option value="Pedido">Data do pedido</option>
            <option value="Entrega">Data de entrega</option>
          </select>
        </div>
        <div class="campo">
          <label for="status">Status</label>
          <select #campoStatus id="status" (change)="status.set(campoStatus.value)">
            <option value="">Todos</option>
            @for (opcao of todosOsStatus; track opcao) {
              <option [value]="opcao">{{ nomes[opcao] }}</option>
            }
          </select>
        </div>
        <div class="campo cliente">
          <label for="cliente">Cliente</label>
          <input
            #campoCliente
            id="cliente"
            type="search"
            placeholder="Nome ou telefone"
            autocomplete="off"
            (input)="cliente.set(campoCliente.value)"
          />
        </div>
      </ng-container>

      @if (consulta.dados(); as d) {
        @if (d.pedidos.length) {
          <h2>Resumo</h2>
          <p>
            <strong>{{ d.pedidos.length | number }}</strong>
            {{ d.pedidos.length === 1 ? 'pedido' : 'pedidos' }}, no total de
            <strong>{{ d.valorEfetivo | currency }}</strong>{{
              d.valorEfetivo === d.valorTotal ? '.' : ''
            }}
            @if (d.valorEfetivo !== d.valorTotal) {
              sem o que foi cancelado ({{ d.valorTotal | currency }} com os cancelados).
            }
          </p>
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Produto</th>
                <th scope="col">Pedidos</th>
                <th scope="col">Entregues</th>
                <th scope="col">Cancelados</th>
                <th scope="col">Falta entregar</th>
              </tr>
            </thead>
            <tbody>
              @for (total of d.totais; track total.produtoId) {
                <tr>
                  <td class="principal">{{ total.produtoNome }}</td>
                  <td data-rotulo="Pedidos">{{ total.quantidade | number }}</td>
                  <td data-rotulo="Entregues">{{ total.quantidadeEntregue | number }}</td>
                  <td data-rotulo="Cancelados">{{ total.quantidadeCancelada | number }}</td>
                  <td data-rotulo="Falta entregar">{{ total.saldo | number }}</td>
                </tr>
              }
            </tbody>
          </table>

          <h2>Pedidos</h2>
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Cliente</th>
                <th scope="col">Pedido</th>
                <th scope="col">Entrega</th>
                <th scope="col">Produtos</th>
                <th scope="col">Total</th>
                <th scope="col">Status</th>
              </tr>
            </thead>
            <tbody>
              @for (pedido of d.pedidos; track pedido.id) {
                <tr>
                  <td class="principal cliente-do-pedido">
                    {{ pedido.clienteNome }}
                    <div>
                      <a [routerLink]="['/pedidos', pedido.id]">Nº {{ pedido.id }}</a>
                    </div>
                  </td>
                  <td class="sem-quebra" data-rotulo="Pedido">
                    {{ pedido.dataPedido | date: 'dd/MM/yy' }}
                  </td>
                  <td class="sem-quebra" data-rotulo="Entrega">
                    {{ pedido.dataEntregaPrevista | date: 'dd/MM/yy' }}
                  </td>
                  <td data-rotulo="Produtos">
                    @for (item of pedido.itens; track item.produtoId) {
                      <div>{{ item.quantidade | number }} × {{ item.produtoNome }}</div>
                    }
                  </td>
                  <td class="sem-quebra" data-rotulo="Total">{{ pedido.valorTotal | currency }}</td>
                  <td class="status" data-rotulo="Status">{{ nomes[pedido.status] }}</td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p>Nenhum pedido encontrado com esses filtros.</p>
        }
      }
    </app-moldura-relatorio>
  `,
  styles: `
    .cliente {
      grid-column: 1 / -1;
    }

    /* Espaço para as palavras comuns não serem partidas. */
    .cliente-do-pedido {
      min-width: 7.25rem;
    }

    .status {
      overflow-wrap: normal;
    }
  `,
})
export class RelatorioPedidos {
  protected readonly nomes = NOMES_DOS_STATUS;
  protected readonly todosOsStatus = Object.keys(NOMES_DOS_STATUS) as StatusPedido[];

  protected readonly periodo = signal(mesAtual());
  protected readonly por = signal('Pedido');
  protected readonly status = signal('');
  protected readonly cliente = signal('');

  protected readonly filtro = computed<Filtro>(() => ({
    ...this.periodo(),
    por: this.por(),
    status: this.status(),
    cliente: this.cliente().trim(),
  }));
  protected readonly descricao = computed(() =>
    [
      `Período pela ${this.por() === 'Pedido' ? 'data do pedido' : 'data de entrega'}.`,
      this.status() && `Status: ${this.nomes[this.status() as StatusPedido]}.`,
      this.cliente().trim() && `Cliente: ${this.cliente().trim()}.`,
    ]
      .filter(Boolean)
      .join(' '),
  );
  protected readonly consulta = consultarRelatorio<DadosPedidos>(
    'pedidos',
    computed(() => (erroNoPeriodo(this.periodo()) ? null : this.filtro())),
  );
}
