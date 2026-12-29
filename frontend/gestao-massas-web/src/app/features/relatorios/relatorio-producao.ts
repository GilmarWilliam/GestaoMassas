import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { PesoPipe } from '../../shared/numeros';
import { consultarRelatorio } from './consulta';
import { MolduraRelatorio } from './moldura-relatorio';
import { CampoPeriodo, erroNoPeriodo, mesAtual } from './periodo';
import { DadosProducao, Filtro } from './relatorios.service';

@Component({
  selector: 'app-relatorio-producao',
  imports: [RouterLink, DatePipe, DecimalPipe, PesoPipe, MolduraRelatorio, CampoPeriodo],
  template: `
    <app-moldura-relatorio
      nome="producao"
      titulo="Relatório de produção"
      [filtro]="filtro()"
      [carregado]="!!consulta.dados()"
      [erro]="consulta.erro()"
    >
      <app-periodo filtros [(periodo)]="periodo" />

      @if (consulta.dados(); as d) {
        @if (d.producoes.length) {
          <h2>Quantidade de cada formato</h2>
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Produto</th>
                <th scope="col">Rolos</th>
                <th scope="col">Peso</th>
              </tr>
            </thead>
            <tbody>
              @for (total of d.totais; track total.produtoId) {
                <tr>
                  <td class="principal">{{ total.produtoNome }}</td>
                  <td data-rotulo="Rolos">{{ total.quantidade | number }}</td>
                  <td data-rotulo="Peso">{{ total.pesoGramas | peso }}</td>
                </tr>
              }
            </tbody>
          </table>
          <p class="total">
            Total: <strong>{{ d.pesoTotalGramas | peso }}</strong> em
            {{ d.producoes.length | number }}
            {{ d.producoes.length === 1 ? 'dia de produção' : 'dias de produção' }}
          </p>

          <h2>Produções</h2>
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Data</th>
                <th scope="col">Rolos</th>
                <th scope="col">Peso</th>
                <th scope="col">Plano</th>
              </tr>
            </thead>
            <tbody>
              @for (producao of d.producoes; track producao.id) {
                <tr>
                  <td class="principal">
                    <a [routerLink]="['/producao', producao.id]">{{
                      producao.data | date: "dd/MM/yyyy '('EEE')'"
                    }}</a>
                  </td>
                  <td data-rotulo="Rolos">
                    @for (item of producao.itens; track item.produtoId) {
                      <div>{{ item.quantidade | number }} × {{ item.produtoNome }}</div>
                    }
                  </td>
                  <td data-rotulo="Peso">{{ producao.pesoTotalGramas | peso }}</td>
                  <td data-rotulo="Plano">
                    {{
                      producao.planejamentoId ? 'Nº ' + producao.planejamentoId : 'Fora do plano'
                    }}
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p>Nenhuma produção no período.</p>
        }
      }
    </app-moldura-relatorio>
  `,
})
export class RelatorioProducao {
  protected readonly periodo = signal(mesAtual());
  protected readonly filtro = computed<Filtro>(() => ({ ...this.periodo() }));
  protected readonly consulta = consultarRelatorio<DadosProducao>(
    'producao',
    computed(() => (erroNoPeriodo(this.periodo()) ? null : this.filtro())),
  );
}
