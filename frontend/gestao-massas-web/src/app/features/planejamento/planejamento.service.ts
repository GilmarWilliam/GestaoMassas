import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { ResultadoPaginado } from '../../core/http/resultado-paginado';
import { StatusPedido } from '../pedidos/pedidos.service';

/** As datas são textos no formato "2026-12-23", sem horário. */
export interface Quantidade {
  produtoId: number;
  produtoNome: string;
  quantidade: number;
}

export interface Necessidade {
  produtoId: number;
  produtoNome: string;
  pesoGramas: number;
  demanda: number;
  estoque: number;
  jaPlanejado: number;
  obrigatoria: number;
  estoqueSeguranca: number;
  reposicao: number;
}

export interface PedidoResumo {
  pedidoId: number;
  clienteNome: string;
  dataEntrega: string;
}

export type DiaDaSemana =
  'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

/** Na ordem de Date.getDay(). */
export const DIAS_DA_SEMANA: { valor: DiaDaSemana; nome: string }[] = [
  { valor: 'Sunday', nome: 'Domingo' },
  { valor: 'Monday', nome: 'Segunda-feira' },
  { valor: 'Tuesday', nome: 'Terça-feira' },
  { valor: 'Wednesday', nome: 'Quarta-feira' },
  { valor: 'Thursday', nome: 'Quinta-feira' },
  { valor: 'Friday', nome: 'Sexta-feira' },
  { valor: 'Saturday', nome: 'Sábado' },
];

export interface Simulacao {
  hoje: string;
  dataLimite: string;
  capacidadeDiaGramas: number;
  diasDeProducao: DiaDaSemana[];
  datasOcupadas: string[];
  produtos: Necessidade[];
  diasMinimos: number;
  diasParaMeta: number;
  diasEscolhidos: number;
  semDistribuicaoExata: boolean;
  dias: { data: string; itens: Quantidade[] }[];
  pedidos: PedidoResumo[];
  pedidosDepois: PedidoResumo[];
  haDiasAtrasados: boolean;
}

export interface PedidoAfetado extends PedidoResumo {
  produtoNome: string;
  falta: number;
  diasDeAtraso: number;
}

export interface Avaliacao {
  pedidos: PedidoAfetado[];
  sobras: { produtoId: number; produtoNome: string; sobra: number; estoqueSeguranca: number }[];
}

export interface DiaDoPlano {
  id: number;
  data: string;
  status: 'Previsto' | 'Realizado' | 'Dispensado';
  atrasado: boolean;
  /** Preenchidos no dia realizado, em que os itens são o que foi de fato produzido. */
  producaoId: number | null;
  produzidoEm: string | null;
  itens: Quantidade[];
}

export type StatusPlano = 'Confirmado' | 'Realizado' | 'Encerrado' | 'Cancelado';

export const NOMES_DOS_PLANOS: Record<StatusPlano, string> = {
  Confirmado: 'Em aberto',
  Realizado: 'Concluído',
  Encerrado: 'Encerrado antes do fim',
  Cancelado: 'Cancelado',
};

export interface PlanoResumo {
  id: number;
  dataLimite: string;
  status: StatusPlano;
  dias: DiaDoPlano[];
  totais: Quantidade[];
}

export type SituacaoDaCobertura =
  'CobertoPeloEstoque' | 'CobertoPelaProducao' | 'CobertoComAtraso' | 'Parcial' | 'SemCobertura';

export interface Cobertura extends PedidoAfetado {
  status: StatusPedido;
  produtoId: number;
  saldo: number;
  doEstoque: number;
  daProducao: number;
  ultimaProducao: string | null;
  situacao: SituacaoDaCobertura;
}

export interface ProdutoDoPlano {
  produtoId: number;
  produtoNome: string;
  meta: number;
  produzido: number;
  restante: number;
  planejado: number;
  necessidadeNaConfirmacao: number;
  necessidadeAgora: number;
}

export interface Plano {
  id: number;
  dataLimite: string;
  capacidadeDiaGramas: number;
  status: StatusPlano;
  observacao: string | null;
  versao: number;
  precisaRedistribuir: boolean;
  dias: DiaDoPlano[];
  produtos: ProdutoDoPlano[];
  cobertura: Cobertura[];
}

export interface DiaEnviado {
  data: string;
  itens: { produtoId: number; quantidade: number }[];
}

export interface DadosPlano {
  observacao: string;
  dias: DiaEnviado[];
  necessidadeConferida: { produtoId: number; quantidade: number }[];
}

export interface Configuracao {
  capacidadeDiaGramas: number;
  diasDeProducao: DiaDaSemana[];
}

/** Um plano novo é calculado até uma data; o ajuste usa a data do próprio plano. */
export type Periodo = { dataLimite: string } | { planejamentoId: number };

@Injectable({ providedIn: 'root' })
export class PlanejamentoService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/planejamentos';

  listar(status: StatusPlano | '', pagina: number): Observable<ResultadoPaginado<PlanoResumo>> {
    let params = new HttpParams().set('pagina', pagina);

    if (status) {
      params = params.set('status', status);
    }

    return this.http.get<ResultadoPaginado<PlanoResumo>>(this.url, { params });
  }

  obter(id: number): Observable<Plano> {
    return this.http.get<Plano>(`${this.url}/${id}`);
  }

  cobertura(): Observable<Cobertura[]> {
    return this.http.get<Cobertura[]>(`${this.url}/cobertura`);
  }

  simular(periodo: Periodo, dias?: number): Observable<Simulacao> {
    return this.http.get<Simulacao>(`${this.url}/simulacao`, {
      params: dias === undefined ? { ...periodo } : { ...periodo, dias },
    });
  }

  avaliar(periodo: Periodo, dias: DiaEnviado[]): Observable<Avaliacao> {
    return this.http.post<Avaliacao>(`${this.url}/avaliacao`, { ...periodo, dias });
  }

  confirmar(dados: DadosPlano & { chave: string; dataLimite: string }): Observable<Plano> {
    return this.http.post<Plano>(this.url, dados);
  }

  ajustar(id: number, dados: DadosPlano & { versao: number }): Observable<Plano> {
    return this.http.put<Plano>(`${this.url}/${id}`, dados);
  }

  cancelar({ id, versao }: Plano): Observable<Plano> {
    return this.http.post<Plano>(`${this.url}/${id}/cancelar`, { versao });
  }

  /** Sem nova data, avalia dispensar o dia. */
  avaliarMudanca(planoId: number, diaId: number, novaData?: string): Observable<Avaliacao> {
    return this.http.get<Avaliacao>(`${this.url}/${planoId}/dias/${diaId}/avaliacao`, {
      params: novaData ? { novaData } : {},
    });
  }

  reagendar({ id, versao }: Plano, diaId: number, novaData: string): Observable<Plano> {
    return this.http.post<Plano>(`${this.url}/${id}/dias/${diaId}/reagendar`, { versao, novaData });
  }

  dispensar({ id, versao }: Plano, diaId: number): Observable<Plano> {
    return this.http.post<Plano>(`${this.url}/${id}/dias/${diaId}/dispensar`, { versao });
  }

  obterConfiguracao(): Observable<Configuracao> {
    return this.http.get<Configuracao>('/api/configuracao');
  }

  salvarConfiguracao(dados: Configuracao): Observable<Configuracao> {
    return this.http.put<Configuracao>('/api/configuracao', dados);
  }
}
