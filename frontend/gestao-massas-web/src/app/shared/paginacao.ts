import { Component, computed, input, output } from '@angular/core';

@Component({
  selector: 'app-paginacao',
  template: `
    @if (totalPaginas() > 1) {
      <nav aria-label="Páginas">
        <button
          type="button"
          class="botao secundario"
          [disabled]="pagina() <= 1"
          (click)="mudar.emit(pagina() - 1)"
        >
          Anterior
        </button>
        <span>Página {{ pagina() }} de {{ totalPaginas() }}</span>
        <button
          type="button"
          class="botao secundario"
          [disabled]="pagina() >= totalPaginas()"
          (click)="mudar.emit(pagina() + 1)"
        >
          Próxima
        </button>
      </nav>
    }
  `,
  styles: `
    nav {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: center;
      gap: 1rem;
      margin-top: 1rem;
    }
  `,
})
export class Paginacao {
  readonly pagina = input.required<number>();
  readonly tamanhoPagina = input.required<number>();
  readonly total = input.required<number>();
  readonly mudar = output<number>();

  protected readonly totalPaginas = computed(() => Math.ceil(this.total() / this.tamanhoPagina()));
}
