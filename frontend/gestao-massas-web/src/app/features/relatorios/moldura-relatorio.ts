import { Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink, RouterLinkActive } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { erroNoPeriodo } from './periodo';
import { Filtro, NomeDoRelatorio, RelatoriosService } from './relatorios.service';

/** O que todo relatório tem: escolha do relatório, filtros, Excel, impressão, espera e erros. */
@Component({
  selector: 'app-moldura-relatorio',
  imports: [RouterLink, RouterLinkActive, DatePipe],
  template: `
    <h1>{{ titulo() }}</h1>

    <nav class="nao-imprimir" aria-label="Relatórios">
      @for (opcao of opcoes; track opcao.nome) {
        <a
          class="botao secundario"
          [routerLink]="'/relatorios/' + opcao.nome"
          routerLinkActive="escolhido"
          ariaCurrentWhenActive="page"
          >{{ opcao.titulo }}</a
        >
      }
    </nav>

    <div class="filtros-do-relatorio nao-imprimir"><ng-content select="[filtros]" /></div>

    <p class="so-impressao">
      @if (filtro()['de']; as de) {
        De {{ de + '' | date: 'dd/MM/yyyy' }} até {{ filtro()['ate'] + '' | date: 'dd/MM/yyyy' }}.
      }
      {{ descricao() }} Emitido em {{ agora | date: 'dd/MM/yyyy HH:mm' }}.
    </p>

    @if (erroDosFiltros() || erro() || erroNoExcel(); as mensagem) {
      <p class="mensagem erro" role="alert">{{ mensagem }}</p>
    }

    @if (carregado()) {
      <div class="acoes-formulario nao-imprimir">
        <button type="button" class="botao" [disabled]="baixando()" (click)="baixar()">
          {{ baixando() ? 'Gerando…' : 'Baixar Excel' }}
        </button>
        <button type="button" class="botao secundario" (click)="imprimir()">
          Imprimir ou salvar em PDF
        </button>
      </div>
      <ng-content />
    } @else if (!erroDosFiltros() && !erro()) {
      <p>Carregando…</p>
    }
  `,
  styles: `
    nav {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      margin-bottom: 1.25rem;
    }

    .filtros-do-relatorio {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr));
      gap: 0 1rem;
    }

    .botao.escolhido {
      background: var(--cor-primaria);
      color: #fff;
    }

    .acoes-formulario {
      margin-bottom: 1.25rem;
    }
  `,
})
export class MolduraRelatorio {
  private readonly relatorios = inject(RelatoriosService);

  readonly nome = input.required<NomeDoRelatorio>();
  readonly titulo = input.required<string>();
  readonly filtro = input<Filtro>({});
  /** Filtros escolhidos, por extenso, para a impressão. */
  readonly descricao = input('');
  readonly carregado = input.required<boolean>();
  readonly erro = input('');

  protected readonly opcoes: { nome: NomeDoRelatorio; titulo: string }[] = [
    { nome: 'pedidos', titulo: 'Pedidos' },
    { nome: 'producao', titulo: 'Produção' },
    { nome: 'movimentacoes', titulo: 'Movimentações' },
    { nome: 'estoque', titulo: 'Estoque atual' },
  ];
  protected readonly agora = new Date();
  protected readonly baixando = signal(false);
  protected readonly erroNoExcel = signal('');
  protected readonly erroDosFiltros = computed(() => {
    const { de, ate } = this.filtro();
    return de === undefined ? '' : erroNoPeriodo({ de: `${de}`, ate: `${ate}` });
  });

  protected imprimir(): void {
    window.print();
  }

  protected baixar(): void {
    if (this.baixando()) {
      return;
    }

    this.erroNoExcel.set('');
    this.baixando.set(true);

    this.relatorios.baixarExcel(this.nome(), this.filtro()).subscribe({
      next: () => this.baixando.set(false),
      error: (erro: unknown) => {
        this.erroNoExcel.set(mensagemDeErro(erro));
        this.baixando.set(false);
      },
    });
  }
}
