import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { novaChave } from '../../shared/chave';
import { lerInteiro, numeroEntre } from '../../shared/numeros';
import { EstoqueService, Saldo, TipoLancamento } from './estoque.service';

interface Opcao {
  tipo: TipoLancamento;
  titulo: string;
  ajuda: string;
}

const OPCOES: Opcao[] = [
  {
    tipo: 'Contagem',
    titulo: 'Contei os rolos',
    ajuda: 'Digite quantos rolos existem. O sistema calcula a diferença.',
  },
  { tipo: 'Perda', titulo: 'Perda', ajuda: 'Rolos estragados ou danificados.' },
  { tipo: 'AjustePositivo', titulo: 'Acrescentar', ajuda: 'Soma rolos ao estoque.' },
  { tipo: 'AjusteNegativo', titulo: 'Retirar', ajuda: 'Tira rolos do estoque por outro motivo.' },
];

/** Estoque inicial, enquanto o produto não tem histórico; depois, contagem, perda e ajustes. */
@Component({
  selector: 'app-form-lancamento',
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe],
  templateUrl: './form-lancamento.html',
  styleUrl: './form-lancamento.scss',
})
export class FormLancamento implements OnInit {
  private readonly estoque = inject(EstoqueService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);
  private readonly fb = inject(NonNullableFormBuilder);

  /** A mesma em todas as tentativas deste formulário. */
  private readonly chave = novaChave();

  readonly produtoId = input.required({ transform: numberAttribute });

  protected readonly opcoes = OPCOES;
  protected readonly saldo = signal<Saldo | null>(null);
  protected readonly enviando = signal(false);
  protected readonly erro = signal('');

  protected readonly form = this.fb.group({
    tipo: this.fb.control<TipoLancamento>('Contagem'),
    quantidade: [
      '',
      (campo: AbstractControl<string>) =>
        numeroEntre(
          lerInteiro,
          this.form?.controls.tipo.value === 'Contagem' ? 0 : 1,
          100_000,
        )(campo),
    ],
    motivo: ['', [Validators.required, Validators.pattern(/\S/)]],
  });

  ngOnInit(): void {
    this.form.controls.tipo.valueChanges.subscribe(() =>
      // O zero só vale na contagem.
      this.form.controls.quantidade.updateValueAndValidity(),
    );
    this.carregar();
  }

  private carregar(): void {
    this.estoque.saldos().subscribe({
      next: (saldos) => {
        const saldo = saldos.find((x) => x.produtoId === this.produtoId());

        if (!saldo) {
          this.erro.set('Este produto não está disponível no estoque.');
          return;
        }

        if (!saldo.possuiHistorico) {
          this.form.patchValue({ tipo: 'EstoqueInicial', motivo: 'Estoque inicial' });
        } else if (this.form.value.tipo === 'EstoqueInicial') {
          this.form.patchValue({ tipo: 'Contagem' });
        }

        this.saldo.set(saldo);
      },
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected invalido(campo: 'quantidade' | 'motivo'): boolean {
    const controle = this.form.controls[campo];
    return controle.touched && controle.invalid;
  }

  /** Como o estoque fica depois do lançamento, ou null enquanto a quantidade não for válida. */
  protected saldoDepois(): number | null {
    const { tipo, quantidade } = this.form.getRawValue();
    const valor = lerInteiro(quantidade);
    const atual = this.saldo()!.quantidade;

    if (valor === null || this.form.controls.quantidade.invalid) {
      return null;
    }

    if (tipo === 'Contagem') {
      return valor;
    }

    return tipo === 'Perda' || tipo === 'AjusteNegativo' ? atual - valor : atual + valor;
  }

  protected lancar(): void {
    if (this.enviando()) {
      return;
    }

    this.form.markAllAsTouched();
    const saldo = this.saldo()!;
    const depois = this.saldoDepois();

    if (this.form.invalid || depois === null || depois < 0) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    const { tipo, quantidade, motivo } = this.form.getRawValue();

    this.estoque
      .lancar({
        chave: this.chave,
        produtoId: saldo.produtoId,
        tipo,
        quantidade: lerInteiro(quantidade)!,
        motivo,
        saldoConferido: saldo.quantidade,
      })
      .subscribe({
        next: (movimentacao) => {
          this.aviso.mostrar(
            `Estoque de ${movimentacao.produtoNome} atualizado: ${movimentacao.saldoApos}.`,
          );
          void this.router.navigateByUrl('/estoque');
        },
        error: (erro: unknown) => {
          this.erro.set(mensagemDeErro(erro));
          this.enviando.set(false);

          // Recusado pela regra: mostra o saldo atual. Em falha de conexão não recarrega,
          // porque a nova tentativa precisa levar exatamente os mesmos dados.
          if (erro instanceof HttpErrorResponse && erro.status === 409) {
            this.carregar();
          }
        },
      });
  }
}
