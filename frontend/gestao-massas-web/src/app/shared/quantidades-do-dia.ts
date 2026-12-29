import { Component, input, output } from '@angular/core';

import { PesoPipe, lerInteiro } from './numeros';

export interface ProdutoDoDia {
  produtoId: number;
  produtoNome: string;
  pesoGramas: number;
}

/** O que foi digitado em cada produto, ainda como texto. */
export type Textos = Partial<Record<number, string>>;

/** Vazio vale zero; null é um texto inválido. */
export function lerQuantidade(textos: Textos, produtoId: number): number | null {
  const texto = textos[produtoId]?.trim();
  return texto ? lerInteiro(texto) : 0;
}

/** Null quando alguma quantidade não é um número. */
export function pesoDoDia(textos: Textos, produtos: ProdutoDoDia[]): number | null {
  let peso = 0;

  for (const produto of produtos) {
    const quantidade = lerQuantidade(textos, produto.produtoId);
    if (quantidade === null) {
      return null;
    }
    peso += quantidade * produto.pesoGramas;
  }

  return peso;
}

export function paraTextos(itens: { produtoId: number; quantidade: number }[]): Textos {
  return Object.fromEntries(itens.map((x) => [x.produtoId, String(x.quantidade)]));
}

export function paraQuantidades(textos: Textos, produtos: ProdutoDoDia[]) {
  return produtos.map(({ produtoId }) => ({
    produtoId,
    quantidade: lerQuantidade(textos, produtoId) ?? 0,
  }));
}

/** Quantidade de cada produto em um dia, com o aviso de quanto falta para fechar o peso. */
@Component({
  selector: 'app-quantidades-do-dia',
  imports: [PesoPipe],
  template: `
    <div class="produtos">
      @for (produto of produtos(); track produto.produtoId) {
        <div class="campo">
          <label [for]="prefixo() + '-' + produto.produtoId">{{ produto.produtoNome }}</label>
          <input
            #quantidade
            [id]="prefixo() + '-' + produto.produtoId"
            type="text"
            inputmode="numeric"
            autocomplete="off"
            placeholder="0"
            [value]="textos()[produto.produtoId] ?? ''"
            [attr.aria-describedby]="prefixo() + '-peso'"
            (input)="mudar.emit({ produtoId: produto.produtoId, texto: quantidade.value })"
          />
        </div>
      }
    </div>
    @let peso = calcularPeso();
    <p
      [id]="prefixo() + '-peso'"
      class="mensagem peso"
      [class.sucesso]="peso === capacidade()"
      [class.erro]="peso !== capacidade()"
      aria-live="polite"
    >
      @if (peso === null) {
        Digite só números.
      } @else if (peso === capacidade()) {
        Fechado: {{ peso | peso }}
      } @else if (peso < capacidade()) {
        Faltam {{ capacidade() - peso | peso }}
      } @else {
        Passou {{ peso - capacidade() | peso }}
      }
    </p>
  `,
  styles: `
    .produtos {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 0 1rem;
      align-items: end;

      label {
        font-weight: 400;
      }
    }

    .peso {
      margin: 0;
      font-weight: 600;
    }
  `,
})
export class QuantidadesDoDia {
  readonly produtos = input.required<ProdutoDoDia[]>();
  readonly textos = input.required<Textos>();
  readonly capacidade = input.required<number>();

  /** Diferencia os campos quando há mais de um dia na tela. */
  readonly prefixo = input.required<string>();
  readonly mudar = output<{ produtoId: number; texto: string }>();

  protected calcularPeso(): number | null {
    return pesoDoDia(this.textos(), this.produtos());
  }
}
