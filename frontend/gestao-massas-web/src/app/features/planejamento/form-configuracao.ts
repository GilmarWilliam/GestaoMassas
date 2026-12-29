import { formatNumber } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { lerInteiro } from '../../shared/numeros';
import { DIAS_DA_SEMANA, DiaDaSemana, PlanejamentoService } from './planejamento.service';

/** Dias da semana em que há produção e quanto se produz em cada um. */
@Component({
  selector: 'app-form-configuracao',
  imports: [RouterLink],
  template: `
    <h1>Dias de produção</h1>

    @if (carregado()) {
      <form class="cartao" (submit)="$event.preventDefault(); salvar()">
        <fieldset>
          <legend>Em quais dias da semana há produção?</legend>
          <p class="ajuda">
            O sistema sugere datas só nesses dias. Você ainda pode escolher outra data em cada
            plano.
          </p>
          @for (dia of semana; track dia.valor) {
            <label class="opcao">
              <input
                type="checkbox"
                [checked]="marcados().includes(dia.valor)"
                (change)="alternar(dia.valor)"
              />
              {{ dia.nome }}
            </label>
          }
          @if (!marcados().length) {
            <p class="erro-campo" role="alert">Marque ao menos um dia da semana.</p>
          }
        </fieldset>

        <div class="campo">
          <label for="capacidade">Produção de cada dia, em kg</label>
          <input
            #campo
            id="capacidade"
            type="text"
            inputmode="numeric"
            autocomplete="off"
            [value]="capacidade()"
            [attr.aria-invalid]="!quilos()"
            aria-describedby="ajuda-capacidade"
            (input)="capacidade.set(campo.value)"
          />
          <p id="ajuda-capacidade" class="ajuda">
            Vale para os próximos planos. Os já confirmados não mudam.
          </p>
          @if (!quilos()) {
            <p class="erro-campo" role="alert">Informe os quilos, entre 1 e 10.000, sem vírgula.</p>
          }
        </div>

        @if (erro()) {
          <p class="mensagem erro" role="alert">{{ erro() }}</p>
        }

        <div class="acoes-formulario">
          <button type="submit" class="botao" [disabled]="salvando()">
            {{ salvando() ? 'Salvando…' : 'Salvar' }}
          </button>
          <a class="botao secundario" routerLink="/planejamento">Voltar</a>
        </div>
      </form>
    } @else if (erro()) {
      <p class="mensagem erro" role="alert">{{ erro() }}</p>
      <a class="botao secundario" routerLink="/planejamento">Voltar</a>
    } @else {
      <p>Carregando…</p>
    }
  `,
  styles: `
    fieldset {
      min-width: 0;
      margin: 0 0 1rem;
      padding: 0;
      border: 0;
    }

    legend {
      padding: 0;
      font-weight: 600;
    }

    .opcao {
      margin: 0;
    }
  `,
})
export class FormConfiguracao implements OnInit {
  private readonly planejamento = inject(PlanejamentoService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);

  protected readonly semana = DIAS_DA_SEMANA;
  protected readonly marcados = signal<DiaDaSemana[]>([]);
  protected readonly capacidade = signal('');
  protected readonly carregado = signal(false);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');

  ngOnInit(): void {
    this.planejamento.obterConfiguracao().subscribe({
      next: (configuracao) => {
        this.marcados.set(configuracao.diasDeProducao);
        this.capacidade.set(formatNumber(configuracao.capacidadeDiaGramas / 1000, 'pt-BR'));
        this.carregado.set(true);
      },
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected alternar(dia: DiaDaSemana): void {
    this.marcados.update((dias) =>
      dias.includes(dia) ? dias.filter((x) => x !== dia) : [...dias, dia],
    );
  }

  /** Null quando o texto não é um número entre os limites. */
  protected quilos(): number | null {
    const valor = lerInteiro(this.capacidade());
    return valor !== null && valor >= 1 && valor <= 10_000 ? valor : null;
  }

  protected salvar(): void {
    const quilos = this.quilos();

    if (this.salvando() || !quilos || !this.marcados().length) {
      return;
    }

    this.erro.set('');
    this.salvando.set(true);

    this.planejamento
      .salvarConfiguracao({ capacidadeDiaGramas: quilos * 1000, diasDeProducao: this.marcados() })
      .subscribe({
        next: () => {
          this.aviso.mostrar('Dias de produção salvos.');
          void this.router.navigateByUrl('/planejamento');
        },
        error: (erro: unknown) => {
          this.erro.set(mensagemDeErro(erro));
          this.salvando.set(false);
        },
      });
  }
}
