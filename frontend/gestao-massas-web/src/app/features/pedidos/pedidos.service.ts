import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { ResultadoPaginado } from '../../core/http/resultado-paginado';

export type StatusPedido =
  'Pendente' | 'Confirmado' | 'EmProducao' | 'Pronto' | 'Entregue' | 'Encerrado' | 'Cancelado';

export const NOMES_DOS_STATUS: Record<StatusPedido, string> = {
  Pendente: 'Pendente',
  Confirmado: 'Confirmado',
  EmProducao: 'Em produção',
  Pronto: 'Pronto para entrega',
  Entregue: 'Entregue',
  Encerrado: 'Encerrado',
  Cancelado: 'Cancelado',
};

export interface ItemPedido {
  produtoId: number;
  produtoNome: string;
  quantidade: number;
  precoUnitario: number;
  valorTotal: number;
  quantidadeEntregue: number;
  quantidadeCancelada: number;
  /** Rolos que ainda faltam entregar. */
  saldo: number;
}

/** As datas são textos no formato "2026-12-23", sem horário. */
export interface Pedido {
  id: number;
  tipo: 'Encomenda' | 'Balcao';
  /** Vazio na venda de balcão. */
  clienteId: number | null;
  clienteNome: string;
  dataPedido: string;
  dataEntregaPrevista: string;
  status: StatusPedido;
  observacoes: string | null;
  versao: number;
  itens: ItemPedido[];
  valorTotal: number;
  /** Valor sem o que foi cancelado. */
  valorEfetivo: number;
}

export const temEntrega = (pedido: Pedido): boolean =>
  pedido.itens.some((x) => x.quantidadeEntregue > 0);

/** Parte já foi entregue e ainda falta outra. */
export const entregaParcial = (pedido: Pedido): boolean =>
  temEntrega(pedido) && pedido.itens.some((x) => x.saldo > 0);

export interface DadosPedido {
  clienteId: number;
  dataPedido: string;
  dataEntregaPrevista: string;
  observacoes: string;
  itens: { produtoId: number; quantidade: number; precoUnitario: number }[];
}

export interface FiltroPedidos {
  cliente: string;
  status: StatusPedido[];
  entregaDe: string;
  entregaAte: string;
  pagina: number;
}

@Injectable({ providedIn: 'root' })
export class PedidosService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/pedidos';

  listar(filtro: FiltroPedidos): Observable<ResultadoPaginado<Pedido>> {
    let params = new HttpParams().set('pagina', filtro.pagina);

    for (const campo of ['cliente', 'entregaDe', 'entregaAte'] as const) {
      if (filtro[campo].trim()) {
        params = params.set(campo, filtro[campo].trim());
      }
    }

    for (const status of filtro.status) {
      params = params.append('status', status);
    }

    return this.http.get<ResultadoPaginado<Pedido>>(this.url, { params });
  }

  obter(id: number): Observable<Pedido> {
    return this.http.get<Pedido>(`${this.url}/${id}`);
  }

  criar(dados: DadosPedido & { chave: string }): Observable<Pedido> {
    return this.http.post<Pedido>(this.url, dados);
  }

  atualizar(id: number, dados: DadosPedido & { versao: number }): Observable<Pedido> {
    return this.http.put<Pedido>(`${this.url}/${id}`, dados);
  }

  confirmar({ id, versao }: Pedido): Observable<Pedido> {
    return this.http.post<Pedido>(`${this.url}/${id}/confirmar`, { versao });
  }

  marcarPronto({ id, versao }: Pick<Pedido, 'id' | 'versao'>): Observable<Pedido> {
    return this.http.post<Pedido>(`${this.url}/${id}/pronto`, { versao });
  }

  encerrarSaldo({ id, versao }: Pedido): Observable<Pedido> {
    return this.http.post<Pedido>(`${this.url}/${id}/encerrar`, { versao });
  }

  cancelar({ id, versao }: Pedido): Observable<Pedido> {
    return this.http.post<Pedido>(`${this.url}/${id}/cancelar`, { versao });
  }
}
