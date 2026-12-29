import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, from, switchMap, tap, throwError } from 'rxjs';

import { Movimentacao } from '../estoque/estoque.service';
import { Pedido } from '../pedidos/pedidos.service';
import { Quantidade } from '../planejamento/planejamento.service';

export type NomeDoRelatorio = 'pedidos' | 'producao' | 'movimentacoes' | 'estoque';

/** Campos vazios não são enviados. */
export type Filtro = Record<string, string | string[]>;

export interface DadosPedidos {
  pedidos: Pedido[];
  totais: {
    produtoId: number;
    produtoNome: string;
    quantidade: number;
    quantidadeEntregue: number;
    quantidadeCancelada: number;
    saldo: number;
  }[];
  valorTotal: number;
  valorEfetivo: number;
}

export interface DadosProducao {
  producoes: {
    id: number;
    data: string;
    planejamentoId: number | null;
    pesoTotalGramas: number;
    itens: Quantidade[];
  }[];
  totais: { produtoId: number; produtoNome: string; quantidade: number; pesoGramas: number }[];
  pesoTotalGramas: number;
}

export interface DadosMovimentacoes {
  movimentacoes: Movimentacao[];
  totais: { produtoId: number; produtoNome: string; entradas: number; saidas: number }[];
}

@Injectable({ providedIn: 'root' })
export class RelatoriosService {
  private readonly http = inject(HttpClient);

  consultar<T>(nome: NomeDoRelatorio, filtro: Filtro): Observable<T> {
    return this.http.get<T>(`/api/relatorios/${nome}`, { params: semVazios(filtro) });
  }

  /** Baixa a planilha com os mesmos filtros da tela. */
  baixarExcel(nome: NomeDoRelatorio, filtro: Filtro): Observable<unknown> {
    return this.http
      .get(`/api/relatorios/${nome}/excel`, { params: semVazios(filtro), responseType: 'blob' })
      .pipe(
        tap((arquivo) => salvar(arquivo, `${nome}.xlsx`)),
        catchError(lerErro),
      );
  }
}

function semVazios(filtro: Filtro): Filtro {
  return Object.fromEntries(Object.entries(filtro).filter(([, valor]) => valor.length));
}

function salvar(arquivo: Blob, nome: string): void {
  const link = document.createElement('a');
  link.href = URL.createObjectURL(arquivo);
  link.download = nome;
  link.click();
  // O navegador precisa do endereço até começar a baixar.
  setTimeout(() => URL.revokeObjectURL(link.href), 10_000);
}

/** Ao pedir um arquivo, a mensagem de erro também chega como arquivo. */
function lerErro(erro: HttpErrorResponse): Observable<never> {
  if (!(erro.error instanceof Blob)) {
    return throwError(() => erro);
  }

  return from(erro.error.text()).pipe(
    switchMap((texto) => {
      let corpo: unknown = null;
      try {
        corpo = JSON.parse(texto);
      } catch {
        // Sem mensagem da API, vale o texto padrão.
      }
      const { status, statusText, headers } = erro;
      return throwError(() => new HttpErrorResponse({ error: corpo, status, statusText, headers }));
    }),
  );
}
