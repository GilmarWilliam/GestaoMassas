import { formatDate } from '@angular/common';
import { Component, model } from '@angular/core';

export interface Periodo {
  de: string;
  ate: string;
}

const paraTexto = (data: Date): string => formatDate(data, 'yyyy-MM-dd', 'pt-BR');

export function mesAtual(): Periodo {
  const hoje = new Date();
  return {
    de: paraTexto(new Date(hoje.getFullYear(), hoje.getMonth(), 1)),
    ate: paraTexto(new Date(hoje.getFullYear(), hoje.getMonth() + 1, 0)),
  };
}

export function erroNoPeriodo({ de, ate }: Periodo): string {
  if (!de || !ate) {
    return 'Informe as duas datas.';
  }
  return ate < de ? 'A data final deve ser igual ou depois da inicial.' : '';
}

@Component({
  selector: 'app-periodo',
  template: `
    <div class="campo">
      <label for="de">De</label>
      <input
        #de
        id="de"
        type="date"
        max="9999-12-31"
        [value]="periodo().de"
        (change)="periodo.set({ de: de.value, ate: periodo().ate })"
      />
    </div>
    <div class="campo">
      <label for="ate">Até</label>
      <input
        #ate
        id="ate"
        type="date"
        max="9999-12-31"
        [value]="periodo().ate"
        (change)="periodo.set({ de: periodo().de, ate: ate.value })"
      />
    </div>
  `,
  // Os campos entram direto na grade de filtros da tela.
  styles: `
    :host {
      display: contents;
    }
  `,
})
export class CampoPeriodo {
  readonly periodo = model.required<Periodo>();
}
