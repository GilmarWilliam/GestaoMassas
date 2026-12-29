import { DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { PesoPipe } from '../../shared/numeros';
import { EstoqueService, Saldo } from '../estoque/estoque.service';
import { MolduraRelatorio } from './moldura-relatorio';

@Component({
  selector: 'app-relatorio-estoque',
  imports: [DecimalPipe, PesoPipe, MolduraRelatorio],
  template: `
    <app-moldura-relatorio
      nome="estoque"
      titulo="Estoque atual"
      [carregado]="!!saldos()"
      [erro]="erro()"
    >
      @if (saldos(); as lista) {
        @if (lista.length) {
          <table class="tabela">
            <thead>
              <tr>
                <th scope="col">Produto</th>
                <th scope="col">Rolos</th>
                <th scope="col">Peso</th>
                <th scope="col">Segurança</th>
                <th scope="col">Situação</th>
              </tr>
            </thead>
            <tbody>
              @for (saldo of lista; track saldo.produtoId) {
                <tr>
                  <td class="principal">{{ saldo.produtoNome }}</td>
                  <td data-rotulo="Rolos">{{ saldo.quantidade | number }}</td>
                  <td data-rotulo="Peso">{{ saldo.quantidade * saldo.pesoGramas | peso }}</td>
                  <td data-rotulo="Estoque de segurança">{{ saldo.estoqueSeguranca | number }}</td>
                  <td data-rotulo="Situação">
                    {{
                      !saldo.produtoAtivo
                        ? 'Produto inativo'
                        : saldo.abaixoDaSeguranca
                          ? 'Abaixo da segurança'
                          : 'Em dia'
                    }}
                  </td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p>Nenhum produto ativo.</p>
        }
      }
    </app-moldura-relatorio>
  `,
})
export class RelatorioEstoque implements OnInit {
  private readonly estoque = inject(EstoqueService);

  protected readonly saldos = signal<Saldo[] | null>(null);
  protected readonly erro = signal('');

  ngOnInit(): void {
    this.estoque.saldos().subscribe({
      next: (saldos) => this.saldos.set(saldos),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
