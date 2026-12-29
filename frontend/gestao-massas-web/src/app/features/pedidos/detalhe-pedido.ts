import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { EntregasDoPedido } from '../entregas/entregas-do-pedido';
import {
  NOMES_DOS_STATUS,
  Pedido,
  PedidosService,
  entregaParcial,
  temEntrega,
} from './pedidos.service';

@Component({
  selector: 'app-detalhe-pedido',
  imports: [RouterLink, EntregasDoPedido, CurrencyPipe, DatePipe, DecimalPipe],
  templateUrl: './detalhe-pedido.html',
})
export class DetalhePedido implements OnInit {
  private readonly pedidos = inject(PedidosService);
  private readonly aviso = inject(AvisoService);

  protected readonly nomes = NOMES_DOS_STATUS;
  protected readonly temEntrega = temEntrega;
  protected readonly entregaParcial = entregaParcial;

  readonly id = input.required({ transform: numberAttribute });

  protected readonly pedido = signal<Pedido | null>(null);
  protected readonly erro = signal('');
  protected readonly enviando = signal(false);

  /** Pergunta que está na tela antes de uma ação sem volta. */
  protected readonly perguntando = signal<'cancelar' | 'encerrar' | null>(null);

  ngOnInit(): void {
    this.carregar();
  }

  protected confirmar(pedido: Pedido): void {
    this.executar(pedido, 'confirmar', 'confirmado');
  }

  protected marcarPronto(pedido: Pedido): void {
    this.executar(pedido, 'marcarPronto', 'pronto para entrega');
  }

  protected cancelar(pedido: Pedido): void {
    this.executar(pedido, 'cancelar', 'cancelado');
  }

  protected encerrarSaldo(pedido: Pedido): void {
    this.executar(pedido, 'encerrarSaldo', 'encerrado');
  }

  /** Parte cancelada de um pedido que não foi cancelado por inteiro. */
  protected temCancelada(pedido: Pedido): boolean {
    return pedido.status !== 'Cancelado' && pedido.itens.some((x) => x.quantidadeCancelada > 0);
  }

  /** Aberto para entrega: confirmado e ainda com saldo. */
  protected podeEntregar({ status }: Pedido): boolean {
    return status === 'Confirmado' || status === 'EmProducao' || status === 'Pronto';
  }

  private executar(
    pedido: Pedido,
    acao: 'confirmar' | 'marcarPronto' | 'encerrarSaldo' | 'cancelar',
    resultado: string,
  ): void {
    if (this.enviando()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    this.pedidos[acao](pedido).subscribe({
      next: (atualizado) => {
        this.pedido.set(atualizado);
        this.aviso.mostrar(`Pedido nº ${pedido.id} ${resultado}.`);
        this.enviando.set(false);
        this.perguntando.set(null);
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.enviando.set(false);
        this.perguntando.set(null);
        // A recusa pode indicar que o pedido mudou: mostra os dados atuais.
        this.carregar();
      },
    });
  }

  protected carregar(): void {
    this.pedidos.obter(this.id()).subscribe({
      next: (pedido) => this.pedido.set(pedido),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
