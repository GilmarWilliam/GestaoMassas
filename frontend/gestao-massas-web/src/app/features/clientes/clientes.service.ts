import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { ResultadoPaginado } from '../../core/http/resultado-paginado';

export interface DadosCliente {
  nome: string;
  telefone: string | null;
  endereco: string | null;
  observacoes: string | null;
}

export interface Cliente extends DadosCliente {
  id: number;
  ativo: boolean;
}

export type Situacao = 'ativos' | 'inativos' | 'todos';

export interface FiltroClientes {
  pesquisa: string;
  situacao: Situacao;
  pagina: number;
}

@Injectable({ providedIn: 'root' })
export class ClientesService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/clientes';

  listar(filtro: FiltroClientes): Observable<ResultadoPaginado<Cliente>> {
    let params = new HttpParams().set('pagina', filtro.pagina);

    if (filtro.pesquisa.trim()) {
      params = params.set('pesquisa', filtro.pesquisa.trim());
    }

    if (filtro.situacao !== 'todos') {
      params = params.set('ativo', filtro.situacao === 'ativos');
    }

    return this.http.get<ResultadoPaginado<Cliente>>(this.url, { params });
  }

  obter(id: number): Observable<Cliente> {
    return this.http.get<Cliente>(`${this.url}/${id}`);
  }

  criar(dados: DadosCliente): Observable<Cliente> {
    return this.http.post<Cliente>(this.url, dados);
  }

  atualizar(id: number, dados: DadosCliente & { ativo: boolean }): Observable<Cliente> {
    return this.http.put<Cliente>(`${this.url}/${id}`, dados);
  }
}
