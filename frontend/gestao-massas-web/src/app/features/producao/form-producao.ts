import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { catchError, debounceTime, of, switchMap } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { novaChave } from '../../shared/chave';
import {
  ProdutoDoDia,
  QuantidadesDoDia,
  Textos,
  paraQuantidades,
  paraTextos,
  pesoDoDia,
} from '../../shared/quantidades-do-dia';
import { AvisosDaAvaliacao } from '../planejamento/avisos-da-avaliacao';
import {
  AvaliacaoDaProducao,
  DadosProducao,
  DiaAberto,
  FormularioDaProducao,
  ProducaoService,
} from './producao.service';

const FORA_DO_PLANO = 'fora';

interface DiaDividido {
  dia: DiaAberto;
  textos: Textos;
}

/**
 * Registra a massa feita em uma data. A API diz como ficam os dias que faltam no plano e quais pedidos
 * são prejudicados; a tela só soma os pesos.
 */
@Component({
  selector: 'app-form-producao',
  imports: [RouterLink, DatePipe, DecimalPipe, QuantidadesDoDia, AvisosDaAvaliacao],
  templateUrl: './form-producao.html',
  styles: `
    section,
    .escolha,
    .dias {
      margin: 0 0 1.25rem;
    }

    .sem-quebra {
      white-space: nowrap;
    }

    .opcao {
      padding: 0.375rem 0;
    }
  `,
})
export class FormProducao implements OnInit {
  private readonly producao = inject(ProducaoService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);

  /** A mesma em todas as tentativas deste formulário. */
  private readonly chave = novaChave();

  protected readonly foraDoPlano = FORA_DO_PLANO;
  protected readonly data = signal('');
  protected readonly formulario = signal<FormularioDaProducao | null>(null);

  /** Id do dia do plano, "fora" ou null enquanto ela não escolher. */
  protected readonly escolha = signal<number | typeof FORA_DO_PLANO | null>(null);
  protected readonly textos = signal<Textos>({});
  protected readonly novaDataDoOutro = signal('');
  protected readonly observacao = signal('');

  protected readonly divisao = signal<DiaDividido[]>([]);
  protected readonly usarNovaDivisao = signal(true);
  protected readonly avaliacao = signal<AvaliacaoDaProducao | null>(null);
  protected readonly avaliando = signal(false);

  protected readonly carregando = signal(false);
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected readonly produtos = computed<ProdutoDoDia[]>(() =>
    (this.formulario()?.produtos ?? []).map((x) => ({
      produtoId: x.id,
      produtoNome: x.nome,
      pesoGramas: x.pesoGramas,
    })),
  );
  protected readonly dia = computed(() =>
    this.formulario()?.dias.find((x) => x.id === this.escolha()),
  );

  /** Dia previsto para a data informada. Só ele pode ser registrado nela, a não ser que mude de data. */
  protected readonly diaDaData = computed(() =>
    this.formulario()?.dias.find((x) => x.data === this.formulario()!.data),
  );
  protected readonly outroDia = computed(() => {
    const daData = this.diaDaData();
    return this.dia() && daData && daData.id !== this.dia()!.id ? daData : undefined;
  });
  protected readonly capacidade = computed(
    () => this.dia()?.capacidadeDiaGramas ?? this.formulario()?.capacidadeDiaGramas ?? 0,
  );
  protected readonly erroNaNovaData = computed(() => {
    const formulario = this.formulario();
    const data = this.novaDataDoOutro();

    if (!this.outroDia() || !formulario) {
      return '';
    }
    if (!data) {
      return 'Escolha a nova data.';
    }
    if (data < formulario.hoje) {
      return 'Essa data já passou.';
    }
    // A data do dia que está sendo registrado fica livre.
    return data === formulario.data ||
      (data !== this.dia()!.data && formulario.datasOcupadas.includes(data))
      ? 'Já existe produção nessa data.'
      : '';
  });

  /** O que foi produzido está completo e pode ser avaliado. */
  private readonly producaoFechada = computed(
    () =>
      !!this.formulario() &&
      !this.formulario()!.producaoNaData &&
      this.escolha() !== null &&
      !this.erroNaNovaData() &&
      pesoDoDia(this.textos(), this.produtos()) === this.capacidade(),
  );
  private readonly divisaoFechada = computed(
    () =>
      !this.usarNovaDivisao() ||
      this.divisao().every((x) => pesoDoDia(x.textos, this.produtos()) === this.capacidade()),
  );
  protected readonly pronto = computed(() => this.producaoFechada() && this.divisaoFechada());

  private readonly base = computed(() => (this.producaoFechada() ? this.paraEnvio(null) : null));

  constructor() {
    // Mudou a produção: pede uma nova proposta para os dias que faltam.
    toObservable(this.base)
      .pipe(
        switchMap((dados) => {
          this.avaliacao.set(null);
          this.divisao.set([]);
          this.usarNovaDivisao.set(true);
          this.avaliando.set(!!dados);
          return of(dados);
        }),
        debounceTime(300),
        switchMap((dados) => this.avaliar(dados)),
        takeUntilDestroyed(),
      )
      .subscribe((avaliacao) => {
        if (avaliacao?.proposta.length) {
          this.divisao.set(
            avaliacao.proposta.map((dia) => ({ dia, textos: paraTextos(dia.itens) })),
          );
          this.reavaliacao.set({});
        } else {
          this.avaliacao.set(avaliacao);
          this.avaliando.set(false);
        }
      });

    // Mudou só a divisão: recalcula o efeito nos pedidos.
    toObservable(this.reavaliacao)
      .pipe(
        debounceTime(300),
        switchMap(() =>
          this.divisao().length && this.pronto()
            ? this.avaliar(this.paraEnvio(this.usarNovaDivisao() ? this.divisao() : null))
            : of(null),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((avaliacao) => {
        if (this.divisao().length) {
          this.avaliacao.set(avaliacao);
          this.avaliando.set(false);
        }
      });
  }

  /** Cada valor novo pede uma reavaliação da divisão atual. */
  private readonly reavaliacao = signal<object>({});

  ngOnInit(): void {
    this.carregar();
  }

  private avaliar(dados: DadosProducao | null) {
    return dados
      ? // Sem a avaliação, a tela só deixa de mostrar os avisos. A API valida tudo ao registrar.
        this.producao.avaliar(dados).pipe(catchError(() => of(null)))
      : of(null);
  }

  protected mudarData(data: string): void {
    this.data.set(data);

    if (data) {
      this.carregar(data);
    }
  }

  protected carregar(data?: string): void {
    this.erro.set('');
    this.carregando.set(true);

    this.producao.formulario(data).subscribe({
      next: (formulario) => {
        // Uma resposta antiga não pode substituir a data que a pessoa escolheu depois.
        if (data !== undefined && data !== this.data()) {
          return;
        }

        this.carregando.set(false);
        this.data.set(formulario.data);
        this.formulario.set(formulario);
        this.novaDataDoOutro.set('');

        const daData = this.diaDaData();
        this.escolher(daData ? daData.id : formulario.dias.length ? null : FORA_DO_PLANO);
      },
      error: (erro: unknown) => {
        this.carregando.set(false);
        this.erro.set(mensagemDeErro(erro));
      },
    });
  }

  /** Traz as quantidades previstas, para ela só corrigir o que saiu diferente. */
  protected escolher(escolha: number | typeof FORA_DO_PLANO | null): void {
    this.escolha.set(escolha);
    this.textos.set(paraTextos(this.dia()?.itens ?? []));

    // A troca mais comum: o dia que ocupava a data vai para a data do que foi adiantado.
    const dia = this.dia();
    this.novaDataDoOutro.set(
      this.outroDia() && dia && dia.data >= this.formulario()!.hoje ? dia.data : '',
    );
  }

  protected mudarQuantidade({ produtoId, texto }: { produtoId: number; texto: string }): void {
    this.textos.update((textos) => ({ ...textos, [produtoId]: texto }));
  }

  protected mudarDivisao(
    indice: number,
    { produtoId, texto }: { produtoId: number; texto: string },
  ): void {
    this.divisao.update((dias) =>
      dias.map((x, i) =>
        i === indice ? { ...x, textos: { ...x.textos, [produtoId]: texto } } : x,
      ),
    );
    this.reavaliar();
  }

  protected escolherDivisao(nova: boolean): void {
    this.usarNovaDivisao.set(nova);
    this.reavaliar();
  }

  private reavaliar(): void {
    this.avaliacao.set(null);
    this.avaliando.set(true);
    this.reavaliacao.set({});
  }

  private paraEnvio(divisao: DiaDividido[] | null): DadosProducao {
    return {
      data: this.formulario()!.data,
      diaId: this.dia()?.id ?? null,
      itens: paraQuantidades(this.textos(), this.produtos()),
      novaDataDoOutroDia: this.outroDia() ? this.novaDataDoOutro() : null,
      redistribuicao:
        divisao?.map((x) => ({
          diaId: x.dia.id,
          itens: paraQuantidades(x.textos, this.produtos()),
        })) ?? null,
    };
  }

  protected registrar(): void {
    if (this.enviando() || this.carregando() || this.avaliando() || !this.pronto()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    const divisao = this.divisao().length && this.usarNovaDivisao() ? this.divisao() : null;

    this.producao
      .registrar({
        ...this.paraEnvio(divisao),
        chave: this.chave,
        observacao: this.observacao(),
      })
      .subscribe({
        next: () => {
          this.aviso.mostrar('Produção registrada. Os rolos já estão no estoque.');
          void this.router.navigateByUrl('/producao');
        },
        error: (erro: unknown) => {
          this.erro.set(mensagemDeErro(erro));
          this.enviando.set(false);
        },
      });
  }
}
