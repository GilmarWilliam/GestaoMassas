import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { PedidosService } from '../pedidos/pedidos.service';
import { PedidoCoberto, ProducaoService } from './producao.service';

/** Pedidos que o estoque já atende, para ela marcar quais separou. */
@Component({
  selector: 'app-pedidos-cobertos',
  imports: [RouterLink, DatePipe, DecimalPipe],
  template: `
    <h2>Pedidos que já podem ser separados</h2>
    @if (erro()) {
      <p class="mensagem erro" role="alert">{{ erro() }}</p>
    }
    @if (pedidos(); as lista) {
      @if (lista.length) {
        <p class="ajuda">O estoque atende todos os rolos destes pedidos.</p>
        <table class="tabela">
          <thead>
            <tr>
              <th scope="col">Cliente</th>
              <th scope="col">Entrega</th>
              <th scope="col">Produtos</th>
              <th scope="col"><span class="so-leitor">Ações</span></th>
            </tr>
          </thead>
          <tbody>
            @for (pedido of lista; track pedido.pedidoId) {
              <tr>
                <td class="principal">
                  <a [routerLink]="['/pedidos', pedido.pedidoId]">{{ pedido.clienteNome }}</a>
                </td>
                <td class="sem-quebra" data-rotulo="Entrega">
                  {{ pedido.dataEntrega | date: 'dd/MM/yyyy' }}
                </td>
                <td data-rotulo="Produtos">
                  @for (item of pedido.itens; track item.produtoId) {
                    <div>{{ item.quantidade | number }} × {{ item.produtoNome }}</div>
                  }
                </td>
                <td class="acoes">
                  <button
                    type="button"
                    class="botao secundario"
                    [disabled]="enviando()"
                    [attr.aria-label]="
                      'Marcar pedido ' +
                      pedido.pedidoId +
                      ' de ' +
                      pedido.clienteNome +
                      ' como pronto'
                    "
                    (click)="marcar(pedido)"
                  >
                    Está pronto
                  </button>
                </td>
              </tr>
            }
          </tbody>
        </table>
      } @else {
        <p>Nenhum pedido aguardando separação.</p>
      }
    } @else if (!erro()) {
      <p>Carregando…</p>
    }
  `,
})
export class PedidosCobertos implements OnInit {
  private readonly producao = inject(ProducaoService);
  private readonly pedidosService = inject(PedidosService);
  private readonly aviso = inject(AvisoService);

  protected readonly pedidos = signal<PedidoCoberto[] | null>(null);
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  ngOnInit(): void {
    this.carregar();
  }

  protected marcar(pedido: PedidoCoberto): void {
    if (this.enviando()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    this.pedidosService.marcarPronto({ id: pedido.pedidoId, versao: pedido.versao }).subscribe({
      next: () => {
        this.aviso.mostrar(`Pedido de ${pedido.clienteNome} pronto para entrega.`);
        this.enviando.set(false);
        this.carregar();
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.enviando.set(false);
        this.carregar();
      },
    });
  }

  private carregar(): void {
    this.producao.pedidosCobertos().subscribe({
      next: (pedidos) => this.pedidos.set(pedidos),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
