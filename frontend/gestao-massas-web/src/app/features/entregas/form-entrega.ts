import { formatDate } from '@angular/common';
import { Component, OnInit, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { novaChave } from '../../shared/chave';
import { EstoqueService } from '../estoque/estoque.service';
import { Pedido, PedidosService } from '../pedidos/pedidos.service';
import { AvisoDeSaida } from './aviso-de-saida';
import { EntregasService, Saida } from './entregas.service';
import { LinhaDeSaida, LinhasDeSaida, linhasValidas, quantidadeDa } from './linhas-de-saida';

/** Entrega de um pedido, inteira ou em partes. Já vem preenchida com o que falta e há no estoque. */
@Component({
  selector: 'app-form-entrega',
  imports: [RouterLink, LinhasDeSaida, AvisoDeSaida],
  template: `
    <h1>Registrar entrega</h1>

    @if (pedido(); as p) {
      <form class="cartao" (submit)="$event.preventDefault(); registrar(p)">
        <p>
          <strong>{{ p.clienteNome }}</strong> — pedido nº {{ p.id }}
        </p>

        <app-linhas-de-saida [linhas]="linhas()" (mudar)="mudar($event)" />

        <div class="campo">
          <label for="data">Data da entrega</label>
          <input
            #campoData
            id="data"
            type="date"
            [max]="hoje"
            [value]="data()"
            [attr.aria-invalid]="!!erroNaData()"
            aria-describedby="erro-data"
            (change)="data.set(campoData.value)"
          />
          <p id="erro-data" class="erro-campo">{{ erroNaData() }}</p>
        </div>

        <div class="campo">
          <label for="observacao">Observação</label>
          <input
            #campoObservacao
            id="observacao"
            type="text"
            maxlength="500"
            autocomplete="off"
            [value]="observacao()"
            (input)="observacao.set(campoObservacao.value)"
          />
        </div>

        <app-aviso-de-saida #aviso [saida]="saida()" />

        @if (erro()) {
          <p class="mensagem erro" role="alert">{{ erro() }}</p>
        }

        <div class="acoes-formulario">
          <button
            type="submit"
            class="botao"
            [disabled]="enviando() || !valido() || aviso.avaliando()"
          >
            {{ enviando() ? 'Registrando…' : 'Registrar entrega' }}
          </button>
          <a class="botao secundario" [routerLink]="['/pedidos', p.id]">Voltar</a>
        </div>
      </form>
    } @else if (erro()) {
      <p class="mensagem erro" role="alert">{{ erro() }}</p>
      <a class="botao secundario" [routerLink]="['/pedidos', id()]">Voltar</a>
    } @else {
      <p>Carregando…</p>
    }
  `,
})
export class FormEntrega implements OnInit {
  private readonly entregas = inject(EntregasService);
  private readonly pedidos = inject(PedidosService);
  private readonly estoque = inject(EstoqueService);
  private readonly router = inject(Router);
  private readonly avisos = inject(AvisoService);

  /** A mesma em todas as tentativas deste formulário, para não baixar o estoque duas vezes. */
  private readonly chave = novaChave();

  readonly id = input.required({ transform: numberAttribute });

  protected readonly hoje = formatDate(new Date(), 'yyyy-MM-dd', 'pt-BR');
  protected readonly pedido = signal<Pedido | null>(null);
  protected readonly linhas = signal<LinhaDeSaida[]>([]);
  protected readonly data = signal(this.hoje);
  protected readonly observacao = signal('');
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected readonly erroNaData = computed(() => {
    if (!this.data()) {
      return 'Informe a data da entrega.';
    }
    return this.data() > this.hoje ? 'Essa data ainda não chegou.' : '';
  });
  protected readonly valido = computed(() => linhasValidas(this.linhas()) && !this.erroNaData());
  protected readonly saida = computed<Saida>(() => ({
    pedidoId: this.id(),
    itens: linhasValidas(this.linhas()) ? this.itens() : [],
  }));

  ngOnInit(): void {
    forkJoin({ pedido: this.pedidos.obter(this.id()), saldos: this.estoque.saldos() }).subscribe({
      next: ({ pedido, saldos }) => {
        if (!['Confirmado', 'EmProducao', 'Pronto'].includes(pedido.status)) {
          this.erro.set(
            pedido.status === 'Pendente'
              ? 'Confirme o pedido antes de registrar a entrega.'
              : 'Este pedido não tem mais nada para entregar.',
          );
          return;
        }

        this.linhas.set(
          pedido.itens
            .filter((item) => item.saldo > 0)
            .map((item) => {
              const estoque = saldos.find((x) => x.produtoId === item.produtoId)?.quantidade ?? 0;
              const quantidade = Math.min(item.saldo, estoque);

              return {
                produtoId: item.produtoId,
                nome: item.produtoNome,
                saldo: item.saldo,
                estoque,
                quantidade: quantidade ? String(quantidade) : '',
              };
            }),
        );
        this.pedido.set(pedido);
      },
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  private itens() {
    return this.linhas()
      .map((x) => ({ produtoId: x.produtoId, quantidade: quantidadeDa(x) }))
      .filter((x) => x.quantidade > 0);
  }

  protected mudar(linha: LinhaDeSaida): void {
    this.linhas.update((linhas) =>
      linhas.map((x) => (x.produtoId === linha.produtoId ? linha : x)),
    );
  }

  protected registrar(pedido: Pedido): void {
    if (this.enviando() || !this.valido()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    this.entregas
      .registrar(pedido.id, {
        chave: this.chave,
        versao: pedido.versao,
        data: this.data(),
        itens: this.itens(),
        observacao: this.observacao(),
      })
      .subscribe({
        next: () => {
          this.avisos.mostrar('Entrega registrada. Os rolos já saíram do estoque.');
          void this.router.navigateByUrl(`/pedidos/${pedido.id}`);
        },
        error: (erro: unknown) => {
          this.erro.set(mensagemDeErro(erro));
          this.enviando.set(false);
        },
      });
  }
}
