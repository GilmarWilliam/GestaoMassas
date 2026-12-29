import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { ResultadoPaginado } from '../../core/http/resultado-paginado';

export interface Saldo {
  produtoId: number;
  produtoNome: string;
  pesoGramas: number;
  produtoAtivo: boolean;
  estoqueSeguranca: number;
  quantidade: number;
  possuiHistorico: boolean;
  abaixoDaSeguranca: boolean;
}

type LancamentoManual = 'EstoqueInicial' | 'AjustePositivo' | 'AjusteNegativo' | 'Perda';

export type OrigemMovimentacao =
  | LancamentoManual
  | 'Producao'
  | 'EstornoProducao'
  | 'Entrega'
  | 'EstornoEntrega'
  | 'VendaBalcao'
  | 'EstornoVendaBalcao';

export const NOMES_DAS_ORIGENS: Record<OrigemMovimentacao, string> = {
  EstoqueInicial: 'Estoque inicial',
  AjustePositivo: 'Ajuste: entrada',
  AjusteNegativo: 'Ajuste: saída',
  Perda: 'Perda',
  Producao: 'Produção',
  EstornoProducao: 'Estorno de produção',
  Entrega: 'Entrega',
  EstornoEntrega: 'Estorno de entrega',
  VendaBalcao: 'Venda de balcão',
  EstornoVendaBalcao: 'Estorno de venda de balcão',
};

export interface Movimentacao {
  id: number;
  produtoId: number;
  produtoNome: string;
  dataHora: string;
  tipo: 'Entrada' | 'Saida';
  origem: OrigemMovimentacao;
  quantidade: number;
  saldoApos: number;
  motivo: string;
}

/** Na contagem, a quantidade é a contada, e a API calcula a diferença. */
export type TipoLancamento = LancamentoManual | 'Contagem';

export interface DadosLancamento {
  chave: string;
  produtoId: number;
  tipo: TipoLancamento;
  quantidade: number;
  motivo: string;
  saldoConferido: number;
}

@Injectable({ providedIn: 'root' })
export class EstoqueService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/estoque';

  saldos(): Observable<Saldo[]> {
    return this.http.get<Saldo[]>(this.url);
  }

  movimentacoes(pagina: number, produtoId?: number): Observable<ResultadoPaginado<Movimentacao>> {
    let params = new HttpParams().set('pagina', pagina);

    if (produtoId !== undefined) {
      params = params.set('produtoId', produtoId);
    }

    return this.http.get<ResultadoPaginado<Movimentacao>>(`${this.url}/movimentacoes`, { params });
  }

  lancar(dados: DadosLancamento): Observable<Movimentacao> {
    return this.http.post<Movimentacao>(`${this.url}/movimentacoes`, dados);
  }
}
