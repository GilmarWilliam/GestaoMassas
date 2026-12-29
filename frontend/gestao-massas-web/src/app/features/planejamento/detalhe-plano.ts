import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, input, numberAttribute, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { AvisosDaAvaliacao } from './avisos-da-avaliacao';
import {
  Avaliacao,
  DiaDoPlano,
  NOMES_DOS_PLANOS,
  PlanejamentoService,
  Plano,
} from './planejamento.service';
import { TabelaCobertura } from './tabela-cobertura';

@Component({
  selector: 'app-detalhe-plano',
  imports: [RouterLink, DatePipe, DecimalPipe, AvisosDaAvaliacao, TabelaCobertura],
  templateUrl: './detalhe-plano.html',
})
export class DetalhePlano implements OnInit {
  private readonly planejamento = inject(PlanejamentoService);
  private readonly aviso = inject(AvisoService);
  private pedidoDeAvaliacao = 0;

  readonly id = input.required({ transform: numberAttribute });

  protected readonly nomes = NOMES_DOS_PLANOS;

  protected readonly plano = signal<Plano | null>(null);
  protected readonly erro = signal('');
  protected readonly enviando = signal(false);
  protected readonly cancelando = signal(false);

  /** Dia que está sendo reagendado ou dispensado, e o efeito disso nos pedidos. */
  protected readonly mudanca = signal<{ dia: DiaDoPlano; acao: 'reagendar' | 'dispensar' } | null>(
    null,
  );
  protected readonly novaData = signal('');
  protected readonly avaliacao = signal<Avaliacao | null>(null);

  protected readonly produtosAbaixo = computed(
    () => this.plano()?.produtos.filter((x) => x.planejado < x.necessidadeAgora) ?? [],
  );
  protected readonly produtosAcima = computed(
    () =>
      this.plano()?.produtos.filter(
        (x) =>
          x.planejado > x.necessidadeAgora &&
          x.necessidadeAgora + x.produzido < x.necessidadeNaConfirmacao,
      ) ?? [],
  );

  protected readonly diasFeitos = computed(
    () => this.plano()?.dias.filter((x) => x.status === 'Realizado').length ?? 0,
  );
  protected readonly diasQueFaltam = computed(
    () => this.plano()?.dias.filter((x) => x.status === 'Previsto').length ?? 0,
  );

  ngOnInit(): void {
    this.carregar();
  }

  protected mudar(dia: DiaDoPlano, acao: 'reagendar' | 'dispensar'): void {
    this.erro.set('');
    this.cancelando.set(false);
    this.novaData.set('');
    this.mudanca.set({ dia, acao });
    this.avaliacao.set(null);
    this.pedidoDeAvaliacao++;

    if (acao === 'dispensar') {
      this.avaliar(dia);
    }
  }

  protected escolherData(dia: DiaDoPlano, data: string): void {
    this.novaData.set(data);
    this.avaliacao.set(null);
    this.pedidoDeAvaliacao++;

    if (data) {
      this.avaliar(dia, data);
    }
  }

  private avaliar(dia: DiaDoPlano, data?: string): void {
    const pedido = this.pedidoDeAvaliacao;

    this.planejamento.avaliarMudanca(this.id(), dia.id, data).subscribe({
      // Só vale a resposta da última escolha.
      next: (avaliacao) => pedido === this.pedidoDeAvaliacao && this.avaliacao.set(avaliacao),
      error: (erro: unknown) =>
        pedido === this.pedidoDeAvaliacao && this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected confirmarMudanca(plano: Plano): void {
    const { dia, acao } = this.mudanca()!;

    if (acao === 'dispensar') {
      this.executar(this.planejamento.dispensar(plano, dia.id), 'Dia dispensado.');
    } else if (this.novaData()) {
      this.executar(
        this.planejamento.reagendar(plano, dia.id, this.novaData()),
        'Produção reagendada.',
      );
    }
  }

  protected cancelar(plano: Plano): void {
    this.executar(
      this.planejamento.cancelar(plano),
      `Plano nº ${plano.id} ${this.diasFeitos() ? 'encerrado' : 'cancelado'}.`,
    );
  }

  protected pedirCancelamento(): void {
    this.mudanca.set(null);
    this.cancelando.set(true);
  }

  private executar(operacao: Observable<Plano>, mensagem: string): void {
    if (this.enviando()) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    operacao.subscribe({
      next: (plano) => {
        this.plano.set(plano);
        this.aviso.mostrar(mensagem);
        this.encerrar();
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.encerrar();
        // A recusa pode indicar que o plano mudou: mostra os dados atuais.
        this.carregar();
      },
    });
  }

  private encerrar(): void {
    this.enviando.set(false);
    this.mudanca.set(null);
    this.cancelando.set(false);
  }

  private carregar(): void {
    this.planejamento.obter(this.id()).subscribe({
      next: (plano) => this.plano.set(plano),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
