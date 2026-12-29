import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { Saldo } from '../estoque/estoque.service';
import { StatusPedido } from '../pedidos/pedidos.service';
import { Quantidade } from '../planejamento/planejamento.service';

export interface Dashboard {
  pendentes: number;
  confirmados: number;
  aguardandoEntrega: number;
  /** Entrega mais distante: a necessidade considera todos os pedidos. */
  necessidadeAte: string;
  necessidade: Quantidade[];
  necessidadeGramas: number;
  estoque: Saldo[];
  proximasEntregas: {
    pedidoId: number;
    clienteNome: string;
    dataEntrega: string;
    atrasada: boolean;
    status: StatusPedido;
    itens: Quantidade[];
  }[];
  producoesRecentes: { id: number; data: string; itens: Quantidade[] }[];
}

@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly http = inject(HttpClient);

  obter(): Observable<Dashboard> {
    return this.http.get<Dashboard>('/api/dashboard');
  }
}
