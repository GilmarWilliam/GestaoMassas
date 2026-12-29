import { CurrencyPipe, formatNumber } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { novaChave } from '../../shared/chave';
import { lerValor } from '../../shared/numeros';
import { EstoqueService } from '../estoque/estoque.service';
import { ProdutosService } from '../produtos/produtos.service';
import { AvisoDeSaida } from './aviso-de-saida';
import { EntregasService, Saida } from './entregas.service';
import { LinhaDeSaida, LinhasDeSaida, linhasValidas, quantidadeDa } from './linhas-de-saida';

/** Venda feita na hora, sem cliente cadastrado: o rolo sai do estoque ao salvar. */
@Component({
  selector: 'app-form-balcao',
  imports: [RouterLink, CurrencyPipe, LinhasDeSaida, AvisoDeSaida],
  template: `
    <h1>Venda de balcão</h1>

    @if (linhas(); as l) {
      <form class="cartao" (submit)="$event.preventDefault(); vender()">
        <p class="ajuda">Para quem compra e leva na hora. Os rolos saem do estoque ao salvar.</p>

        <app-linhas-de-saida [linhas]="l" (mudar)="mudar($event)" />
        @if (!l.length) {
          <p>
            Nenhum produto ativo. <a routerLink="/produtos/novo">Cadastre um produto</a> antes da
            venda.
          </p>
        }

        <p class="total">
          Total: <strong>{{ total() | currency }}</strong>
        </p>

        <div class="campo">
          <label for="comprador">Nome de quem comprou (opcional)</label>
          <input
            #campoComprador
            id="comprador"
            type="text"
            maxlength="150"
            autocomplete="off"
            [value]="comprador()"
            (input)="comprador.set(campoComprador.value)"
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
            {{ enviando() ? 'Registrando…' : 'Registrar venda' }}
          </button>
          <a class="botao secundario" routerLink="/pedidos">Voltar</a>
        </div>
      </form>
    } @else if (erro()) {
      <p class="mensagem erro" role="alert">{{ erro() }}</p>
    } @else {
      <p>Carregando…</p>
    }
  `,
  styles: `
    .ajuda {
      margin-bottom: 0.75rem;
    }
  `,
})
export class FormBalcao implements OnInit {
  private readonly entregas = inject(EntregasService);
  private readonly produtos = inject(ProdutosService);
  private readonly estoque = inject(EstoqueService);
  private readonly router = inject(Router);
  private readonly avisos = inject(AvisoService);

  /** A mesma em todas as tentativas deste formulário, para não vender duas vezes. */
  private readonly chave = novaChave();

  protected readonly linhas = signal<LinhaDeSaida[] | null>(null);
  protected readonly comprador = signal('');
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected readonly valido = computed(() => linhasValidas(this.linhas() ?? []));
  protected readonly itens = computed(() =>
    (this.linhas() ?? [])
      .map((x) => ({
        produtoId: x.produtoId,
        quantidade: quantidadeDa(x),
        precoUnitario: lerValor(x.preco!) ?? 0,
      }))
      .filter((x) => x.quantidade > 0),
  );
  protected readonly total = computed(() =>
    this.itens().reduce((soma, x) => soma + x.quantidade * x.precoUnitario, 0),
  );
  protected readonly saida = computed<Saida>(() => ({
    pedidoId: null,
    itens: this.valido()
      ? this.itens().map(({ produtoId, quantidade }) => ({ produtoId, quantidade }))
      : [],
  }));

  ngOnInit(): void {
    forkJoin({ produtos: this.produtos.listar(), saldos: this.estoque.saldos() }).subscribe({
      next: ({ produtos, saldos }) =>
        this.linhas.set(
          produtos
            .filter((x) => x.ativo)
            .map((x) => ({
              produtoId: x.id,
              nome: x.nome,
              estoque: saldos.find((s) => s.produtoId === x.id)?.quantidade ?? 0,
              quantidade: '',
              preco: formatNumber(x.precoVenda, 'pt-BR', '1.2-2'),
            })),
        ),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected mudar(linha: LinhaDeSaida): void {
    this.linhas.update((linhas) =>
      linhas!.map((x) => (x.produtoId === linha.produtoId ? linha : x)),
    );
  }

  protected vender(): void {
    if (this.enviando() || !this.valido()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    this.entregas
      .vender({ chave: this.chave, comprador: this.comprador(), itens: this.itens() })
      .subscribe({
        next: (venda) => {
          this.avisos.mostrar('Venda registrada. Os rolos já saíram do estoque.');
          void this.router.navigateByUrl(`/pedidos/${venda.pedidoId}`);
        },
        error: (erro: unknown) => {
          this.erro.set(mensagemDeErro(erro));
          this.enviando.set(false);
        },
      });
  }
}
