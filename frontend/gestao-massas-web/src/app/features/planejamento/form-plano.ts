import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { catchError, debounceTime, of, switchMap } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { novaChave } from '../../shared/chave';
import { PesoPipe } from '../../shared/numeros';
import {
  QuantidadesDoDia,
  Textos,
  lerQuantidade,
  paraQuantidades,
  paraTextos,
  pesoDoDia,
} from '../../shared/quantidades-do-dia';
import { AvisosDaAvaliacao } from './avisos-da-avaliacao';
import {
  Avaliacao,
  DIAS_DA_SEMANA,
  DiaEnviado,
  Periodo,
  PlanejamentoService,
  Simulacao,
} from './planejamento.service';

interface DiaEditado {
  data: string;
  quantidades: Textos;
}

/**
 * Plano novo ou, com id na rota, ajuste dos dias que faltam. Os cálculos vêm da API;
 * a tela só soma os pesos para orientar enquanto a pessoa digita.
 */
@Component({
  selector: 'app-form-plano',
  imports: [RouterLink, DatePipe, DecimalPipe, PesoPipe, AvisosDaAvaliacao, QuantidadesDoDia],
  templateUrl: './form-plano.html',
  styleUrl: './form-plano.scss',
})
export class FormPlano implements OnInit {
  private readonly planejamento = inject(PlanejamentoService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);
  private versao = 0;

  /** A mesma em todas as tentativas deste formulário. */
  private readonly chave = novaChave();

  readonly id = input(undefined, {
    transform: (valor: string | undefined) => (valor ? numberAttribute(valor) : undefined),
  });

  /** Data limite sugerida pelo atalho do início. */
  readonly ate = input<string>();

  protected readonly dataLimite = signal('');
  protected readonly simulacao = signal<Simulacao | null>(null);
  protected readonly dias = signal<DiaEditado[]>([]);
  protected readonly observacao = signal('');
  protected readonly avaliacao = signal<Avaliacao | null>(null);
  protected readonly calculando = signal(false);
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected readonly errosNasDatas = computed(() => this.dias().map((_, i) => this.erroNaData(i)));
  protected readonly pesos = computed(() =>
    this.dias().map((dia) => pesoDoDia(dia.quantidades, this.simulacao()?.produtos ?? [])),
  );

  /** Pedidos que o plano digitado ainda não atende, por produto. */
  protected readonly faltas = computed(() =>
    (this.simulacao()?.produtos ?? [])
      .map((produto) => ({
        nome: produto.produtoNome,
        quantidade:
          produto.obrigatoria -
          this.dias().reduce(
            (soma, dia) => soma + (lerQuantidade(dia.quantidades, produto.produtoId) ?? 0),
            0,
          ),
      }))
      .filter((x) => x.quantidade > 0),
  );

  protected readonly pesoFechado = computed(
    () =>
      this.dias().length > 0 &&
      this.pesos().every((peso) => peso === this.simulacao()!.capacidadeDiaGramas) &&
      this.errosNasDatas().every((erro) => !erro),
  );

  protected readonly pronto = computed(() => this.pesoFechado() && !this.faltas().length);

  constructor() {
    toObservable(this.dias)
      .pipe(
        debounceTime(300),
        switchMap((dias) => {
          this.avaliacao.set(null);
          return this.pesoFechado()
            ? this.planejamento
                .avaliar(this.periodo(), this.paraEnvio(dias))
                // Sem a avaliação, a tela só deixa de mostrar os avisos. A API valida tudo ao confirmar.
                .pipe(catchError(() => of(null)))
            : of(null);
        }),
        takeUntilDestroyed(),
      )
      .subscribe((avaliacao) => this.avaliacao.set(avaliacao));
  }

  ngOnInit(): void {
    const id = this.id();

    if (id === undefined) {
      const limite = new Date();
      limite.setDate(limite.getDate() + 7);
      this.mudarDataLimite(this.ate() ?? paraTexto(limite));
      return;
    }

    this.planejamento.obter(id).subscribe({
      next: (plano) => {
        this.versao = plano.versao;
        this.observacao.set(plano.observacao ?? '');
        this.calcular(undefined, () =>
          this.dias.set(
            plano.dias
              .filter((dia) => dia.status === 'Previsto')
              .map((dia) => ({ data: dia.data, quantidades: paraTextos(dia.itens) })),
          ),
        );
      },
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected mudarDataLimite(data: string): void {
    this.dataLimite.set(data);

    if (data) {
      this.calcular();
    }
  }

  /** Recalcula a necessidade e troca os dias pela sugestão, ou pelo que `preencher` definir. */
  protected calcular(quantidadeDeDias?: number, preencher?: () => void): void {
    if (this.enviando()) {
      return;
    }

    this.erro.set('');
    this.calculando.set(true);

    this.planejamento.simular(this.periodo(), quantidadeDeDias).subscribe({
      next: (simulacao) => {
        this.calculando.set(false);

        // Uma resposta antiga não pode substituir a data que a pessoa escolheu depois.
        if (this.id() === undefined && simulacao.dataLimite !== this.dataLimite()) {
          return;
        }

        this.simulacao.set(simulacao);

        if (preencher) {
          preencher();
          return;
        }

        this.dias.set(
          simulacao.semDistribuicaoExata
            ? Array.from({ length: simulacao.diasEscolhidos }, () => ({
                data: '',
                quantidades: {},
              }))
            : simulacao.dias.map((dia) => ({
                data: dia.data,
                quantidades: paraTextos(dia.itens),
              })),
        );
      },
      error: (erro: unknown) => {
        this.calculando.set(false);
        this.erro.set(mensagemDeErro(erro));
      },
    });
  }

  protected mudarData(indice: number, data: string): void {
    this.alterar(indice, (dia) => ({ ...dia, data }));
  }

  protected mudarQuantidade(indice: number, produtoId: number, texto: string): void {
    this.alterar(indice, (dia) => ({
      ...dia,
      quantidades: { ...dia.quantidades, [produtoId]: texto },
    }));
  }

  private alterar(indice: number, mudar: (dia: DiaEditado) => DiaEditado): void {
    this.dias.update((dias) => dias.map((dia, i) => (i === indice ? mudar(dia) : dia)));
  }

  private erroNaData(indice: number): string {
    const simulacao = this.simulacao();
    const { data } = this.dias()[indice];

    if (!data) {
      return 'Escolha a data.';
    }
    if (simulacao && data < simulacao.hoje) {
      return 'Essa data já passou.';
    }
    if (simulacao?.datasOcupadas.includes(data)) {
      return 'Já existe produção nessa data.';
    }
    return this.dias().some((dia, i) => i !== indice && dia.data === data)
      ? 'Use uma data diferente para cada dia.'
      : '';
  }

  /** Só um aviso: produzir fora dos dias configurados é permitido. */
  protected foraDosDias(data: string): boolean {
    return (
      !!data &&
      !this.simulacao()!.diasDeProducao.includes(
        DIAS_DA_SEMANA[new Date(`${data}T12:00:00`).getDay()].valor,
      )
    );
  }

  private periodo(): Periodo {
    const id = this.id();
    return id === undefined ? { dataLimite: this.dataLimite() } : { planejamentoId: id };
  }

  private paraEnvio(dias: DiaEditado[]): DiaEnviado[] {
    return dias.map((dia) => ({
      data: dia.data,
      itens: paraQuantidades(dia.quantidades, this.simulacao()!.produtos),
    }));
  }

  protected confirmar(): void {
    if (this.enviando() || this.calculando() || !this.pronto()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    const id = this.id();
    const dados = {
      observacao: this.observacao(),
      dias: this.paraEnvio(this.dias()),
      necessidadeConferida: this.simulacao()!.produtos.map((x) => ({
        produtoId: x.produtoId,
        quantidade: x.obrigatoria,
      })),
    };
    const envio =
      id === undefined
        ? this.planejamento.confirmar({
            ...dados,
            chave: this.chave,
            dataLimite: this.simulacao()!.dataLimite,
          })
        : this.planejamento.ajustar(id, { ...dados, versao: this.versao });

    envio.subscribe({
      next: (plano) => {
        this.aviso.mostrar(`Plano nº ${plano.id} ${id === undefined ? 'confirmado' : 'ajustado'}.`);
        void this.router.navigateByUrl(`/planejamento/${plano.id}`);
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.enviando.set(false);
      },
    });
  }
}

function paraTexto(data: Date): string {
  const doisDigitos = (valor: number) => String(valor).padStart(2, '0');
  return `${data.getFullYear()}-${doisDigitos(data.getMonth() + 1)}-${doisDigitos(data.getDate())}`;
}
