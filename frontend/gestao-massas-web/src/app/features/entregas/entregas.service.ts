import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { PedidoAfetado } from '../planejamento/planejamento.service';

export interface Entrega {
  id: number;
  pedidoId: number;
  clienteNome: string;
  data: string;
  status: 'Confirmada' | 'Estornada';
  observacao: string | null;
  criadoEm: string;
  estornadaEm: string | null;
  motivoEstorno: string | null;
  itens: { produtoId: number; produtoNome: string; quantidade: number }[];
}

export interface QuantidadeDoProduto {
  produtoId: number;
  quantidade: number;
}

/** Rolos que sairiam do estoque. Sem pedido, é uma venda de balcão. */
export interface Saida {
  pedidoId: number | null;
  itens: QuantidadeDoProduto[];
}

export interface DadosEntrega {
  chave: string;
  versao: number;
  data: string;
  itens: QuantidadeDoProduto[];
  observacao: string;
}

export interface DadosVenda {
  chave: string;
  comprador: string;
  itens: (QuantidadeDoProduto & { precoUnitario: number })[];
}

@Injectable({ providedIn: 'root' })
export class EntregasService {
  private readonly http = inject(HttpClient);

  doPedido(pedidoId: number): Observable<Entrega[]> {
    return this.http.get<Entrega[]>(`/api/pedidos/${pedidoId}/entregas`);
  }

  /** Pedidos que ficariam sem rolos. Não grava nada. */
  avaliar(saida: Saida): Observable<PedidoAfetado[]> {
    return this.http.post<PedidoAfetado[]>('/api/entregas/avaliacao', saida);
  }

  registrar(pedidoId: number, dados: DadosEntrega): Observable<Entrega> {
    return this.http.post<Entrega>(`/api/pedidos/${pedidoId}/entregas`, dados);
  }

  vender(dados: DadosVenda): Observable<Entrega> {
    return this.http.post<Entrega>('/api/entregas/balcao', dados);
  }

  estornar(id: number, motivo: string): Observable<Entrega> {
    return this.http.post<Entrega>(`/api/entregas/${id}/estornar`, { motivo });
  }
}
