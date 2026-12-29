import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, of } from 'rxjs';

import { NOMES_DAS_ORIGENS } from '../estoque/estoque.service';
import { Produto, ProdutosService } from '../produtos/produtos.service';
import { consultarRelatorio } from './consulta';
import { MolduraRelatorio } from './moldura-relatorio';
import { CampoPeriodo, erroNoPeriodo, mesAtual } from './periodo';
import { DadosMovimentacoes, Filtro } from './relatorios.service';

@Component({
  selector: 'app-relatorio-movimentacoes',
  imports: [DatePipe, DecimalPipe, MolduraRelatorio, CampoPeriodo],
  template: `
    <app-moldura-relatorio
      nome="movimentacoes"
      titulo="Movimentações de estoque"
      [filtro]="filtro()"
      [descricao]="descricao()"
      [carregado]="!!consulta.dados()"
      [erro]="consulta.erro()"
    >
      <ng-container filtros>
        <app-periodo [(periodo)]="periodo" />
        <div class="campo">
          <label for="produto">Produto</label>
          <select #campoProduto id="produto" (change)="produtoId.set(campoProduto.value)">
            <option value="">Todos</option>
            @for (produto of produtos(); track produto.id) {
              <option [value]="produto.id">{{ produto.nome }}</option>
            }
          </select>
        </div>
      </ng-container>

      @if (consulta.dados(); as d) {
        @if (d.movimentacoes.length) {
          <h2>Resumo</h2>
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Produto</th>
                <th scope="col">Entradas</th>
                <th scope="col">Saídas</th>
              </tr>
            </thead>
            <tbody>
              @for (total of d.totais; track total.produtoId) {
                <tr>
                  <td class="principal">{{ total.produtoNome }}</td>
                  <td data-rotulo="Entradas">{{ total.entradas | number }}</td>
                  <td data-rotulo="Saídas">{{ total.saidas | number }}</td>
                </tr>
              }
            </tbody>
          </table>

          <h2>Movimentações</h2>
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Data</th>
                <th scope="col">Produto</th>
                <th scope="col">O que aconteceu</th>
                <th scope="col">Quantidade</th>
                <th scope="col">Saldo</th>
              </tr>
            </thead>
            <tbody>
              @for (item of d.movimentacoes; track item.id) {
                <tr>
                  <td class="sem-quebra" data-rotulo="Data">
                    {{ item.dataHora | date: 'dd/MM/yyyy HH:mm' }}
                  </td>
                  <td data-rotulo="Produto">{{ item.produtoNome }}</td>
                  <td data-rotulo="O que aconteceu">
                    {{ origens[item.origem] }}
                    <div class="ajuda">{{ item.motivo }}</div>
                  </td>
                  <td class="sem-quebra" data-rotulo="Quantidade">
                    {{ item.tipo === 'Entrada' ? '+' : '−' }}{{ item.quantidade | number }}
                  </td>
                  <td class="sem-quebra" data-rotulo="Saldo">{{ item.saldoApos | number }}</td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p>Nenhuma movimentação no período.</p>
        }
      }
    </app-moldura-relatorio>
  `,
})
export class RelatorioMovimentacoes {
  protected readonly origens = NOMES_DAS_ORIGENS;

  /** Sem a lista, só o filtro por produto fica indisponível. */
  protected readonly produtos = toSignal(
    inject(ProdutosService)
      .listar()
      .pipe(catchError(() => of<Produto[]>([]))),
    { initialValue: [] },
  );

  protected readonly periodo = signal(mesAtual());
  protected readonly produtoId = signal('');
  protected readonly filtro = computed<Filtro>(() => ({
    ...this.periodo(),
    produtoId: this.produtoId(),
  }));
  protected readonly descricao = computed(() => {
    const produto = this.produtos().find((x) => `${x.id}` === this.produtoId());
    return produto ? `Produto: ${produto.nome}.` : '';
  });
  protected readonly consulta = consultarRelatorio<DadosMovimentacoes>(
    'movimentacoes',
    computed(() => (erroNoPeriodo(this.periodo()) ? null : this.filtro())),
  );
}
