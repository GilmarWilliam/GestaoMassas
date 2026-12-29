import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface DadosProduto {
  nome: string;
  pesoGramas: number;
  precoVenda: number;
  estoqueSeguranca: number;
}

export interface Produto extends DadosProduto {
  id: number;
  ativo: boolean;
}

@Injectable({ providedIn: 'root' })
export class ProdutosService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/produtos';

  listar(): Observable<Produto[]> {
    return this.http.get<Produto[]>(this.url);
  }

  obter(id: number): Observable<Produto> {
    return this.http.get<Produto>(`${this.url}/${id}`);
  }

  criar(dados: DadosProduto): Observable<Produto> {
    return this.http.post<Produto>(this.url, dados);
  }

  atualizar(id: number, dados: DadosProduto & { ativo: boolean }): Observable<Produto> {
    return this.http.put<Produto>(`${this.url}/${id}`, dados);
  }
}
