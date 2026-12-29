import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { Avaliacao, Quantidade } from '../planejamento/planejamento.service';

export interface DiaAberto {
  id: number;
  planejamentoId: number;
  data: string;
  atrasado: boolean;
  capacidadeDiaGramas: number;
  itens: Quantidade[];
}

export interface FormularioDaProducao {
  hoje: string;
  data: string;
  producaoNaData: number | null;
  capacidadeDiaGramas: number;
  produtos: { id: number; nome: string; pesoGramas: number }[];
  dias: DiaAberto[];
  datasOcupadas: string[];
}

export interface QuantidadeEnviada {
  produtoId: number;
  quantidade: number;
}

export interface DadosProducao {
  data: string;
  diaId: number | null;
  itens: QuantidadeEnviada[];
  novaDataDoOutroDia: string | null;
  redistribuicao: { diaId: number; itens: QuantidadeEnviada[] }[] | null;
}

export interface AvaliacaoDaProducao extends Avaliacao {
  precisaRedistribuir: boolean;
  proposta: DiaAberto[];
}

export type StatusProducao = 'Confirmada' | 'Estornada';

export interface ProducaoResumo {
  id: number;
  data: string;
  status: StatusProducao;
  planejamentoId: number | null;
  itens: Quantidade[];
}

export interface Producao extends ProducaoResumo {
  pesoTotalGramas: number;
  observacao: string | null;
  criadoEm: string;
  estornadaEm: string | null;
  motivoEstorno: string | null;
  dataPrevista: string | null;
  voltaAoPlano: boolean;
  precisaDeNovaData: boolean;
}

export interface PedidoCoberto {
  pedidoId: number;
  versao: number;
  clienteNome: string;
  dataEntrega: string;
  itens: Quantidade[];
}

@Injectable({ providedIn: 'root' })
export class ProducaoService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/producoes';

  listar(pagina: number): Observable<ResultadoPaginado<ProducaoResumo>> {
    return this.http.get<ResultadoPaginado<ProducaoResumo>>(this.url, { params: { pagina } });
  }

  obter(id: number): Observable<Producao> {
    return this.http.get<Producao>(`${this.url}/${id}`);
  }

  /** Sem data, vale hoje. */
  formulario(data?: string): Observable<FormularioDaProducao> {
    const params = data ? new HttpParams().set('data', data) : undefined;
    return this.http.get<FormularioDaProducao>(`${this.url}/formulario`, { params });
  }

  avaliar(dados: DadosProducao): Observable<AvaliacaoDaProducao> {
    return this.http.post<AvaliacaoDaProducao>(`${this.url}/avaliacao`, dados);
  }

  registrar(dados: DadosProducao & { chave: string; observacao: string }): Observable<Producao> {
    return this.http.post<Producao>(this.url, dados);
  }

  estornar(id: number, motivo: string, novaData: string | null): Observable<Producao> {
    return this.http.post<Producao>(`${this.url}/${id}/estornar`, { motivo, novaData });
  }

  pedidosCobertos(): Observable<PedidoCoberto[]> {
    return this.http.get<PedidoCoberto[]>(`${this.url}/pedidos-cobertos`);
  }
}
