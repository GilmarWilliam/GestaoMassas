import { DecimalPipe } from '@angular/common';
import { Component, input, output } from '@angular/core';

import { lerInteiro, lerValor } from '../../shared/numeros';

export interface LinhaDeSaida {
  produtoId: number;
  nome: string;
  estoque: number;
  /** Quanto falta entregar do pedido. Vazio na venda de balcão. */
  saldo?: number;
  quantidade: string;
  /** Só na venda de balcão. */
  preco?: string;
}

const PRECO_MAXIMO = 999_999.99;

export const quantidadeDa = (linha: LinhaDeSaida): number =>
  linha.quantidade.trim() ? (lerInteiro(linha.quantidade) ?? 0) : 0;

export function erroNaQuantidade(linha: LinhaDeSaida): string {
  if (!linha.quantidade.trim()) {
    return '';
  }
  if (lerInteiro(linha.quantidade) === null) {
    return 'Digite só números.';
  }
  if (linha.saldo !== undefined && quantidadeDa(linha) > linha.saldo) {
    return `Faltam só ${linha.saldo} neste pedido.`;
  }
  return quantidadeDa(linha) > linha.estoque ? `Há só ${linha.estoque} no estoque.` : '';
}

export function erroNoPreco(linha: LinhaDeSaida): string {
  if (linha.preco === undefined) {
    return '';
  }
  const preco = lerValor(linha.preco);
  return preco === null || preco > PRECO_MAXIMO ? 'Exemplo: 12,50.' : '';
}

export const linhasValidas = (linhas: LinhaDeSaida[]): boolean =>
  linhas.some((x) => quantidadeDa(x) > 0) &&
  linhas.every((x) => !erroNaQuantidade(x) && !erroNoPreco(x));

/** Quantidade de cada produto que sai do estoque, em uma entrega ou venda de balcão. */
@Component({
  selector: 'app-linhas-de-saida',
  imports: [DecimalPipe],
  template: `
    @for (linha of linhas(); track linha.produtoId; let i = $index) {
      @let erroQuantidade = erroNaQuantidade(linha);
      <div class="produto">
        <div class="nome">
          <strong>{{ linha.nome }}</strong>
          <span class="ajuda">
            @if (linha.saldo !== undefined) {
              Falta entregar: {{ linha.saldo | number }} ·
            }
            No estoque: {{ linha.estoque | number }}
          </span>
        </div>
        <div class="campo">
          <label [for]="'quantidade' + i"
            >Quantidade<span class="so-leitor"> de {{ linha.nome }}</span></label
          >
          <input
            #quantidade
            [id]="'quantidade' + i"
            type="text"
            inputmode="numeric"
            autocomplete="off"
            placeholder="0"
            [value]="linha.quantidade"
            [attr.aria-invalid]="!!erroQuantidade"
            [attr.aria-describedby]="'erro-quantidade' + i"
            (input)="mudar.emit({ ...linha, quantidade: quantidade.value })"
          />
          <p [id]="'erro-quantidade' + i" class="erro-campo">{{ erroQuantidade }}</p>
        </div>
        @if (linha.preco !== undefined) {
          <div class="campo">
            <label [for]="'preco' + i"
              >Preço (R$)<span class="so-leitor"> de {{ linha.nome }}</span></label
            >
            <input
              #preco
              [id]="'preco' + i"
              type="text"
              inputmode="decimal"
              autocomplete="off"
              [value]="linha.preco"
              [attr.aria-invalid]="!!erroNoPreco(linha)"
              [attr.aria-describedby]="'erro-preco' + i"
              (input)="mudar.emit({ ...linha, preco: preco.value })"
            />
            <p [id]="'erro-preco' + i" class="erro-campo">{{ erroNoPreco(linha) }}</p>
          </div>
        }
      </div>
    }
  `,
  styles: `
    .produto {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 0 1rem;
      padding: 0.75rem 0 0;
      border-top: 1px solid var(--cor-borda);
    }

    .nome {
      grid-column: 1 / -1;
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: 0 1rem;
      margin-bottom: 0.5rem;
      overflow-wrap: anywhere;
    }

    .ajuda {
      margin: 0;
    }

    .campo {
      margin-bottom: 0.75rem;
    }

    label {
      font-weight: 400;
    }
  `,
})
export class LinhasDeSaida {
  readonly linhas = input.required<LinhaDeSaida[]>();
  readonly mudar = output<LinhaDeSaida>();

  protected readonly erroNaQuantidade = erroNaQuantidade;
  protected readonly erroNoPreco = erroNoPreco;
}
