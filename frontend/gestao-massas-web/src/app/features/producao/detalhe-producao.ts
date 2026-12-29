import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { PesoPipe } from '../../shared/numeros';
import { Producao, ProducaoService } from './producao.service';

@Component({
  selector: 'app-detalhe-producao',
  imports: [RouterLink, DatePipe, DecimalPipe, PesoPipe],
  templateUrl: './detalhe-producao.html',
})
export class DetalheProducao implements OnInit {
  private readonly service = inject(ProducaoService);
  private readonly aviso = inject(AvisoService);

  readonly id = input.required({ transform: numberAttribute });

  protected readonly producao = signal<Producao | null>(null);
  protected readonly erro = signal('');
  protected readonly estornando = signal(false);
  protected readonly enviando = signal(false);
  protected readonly motivo = signal('');
  protected readonly novaData = signal('');

  ngOnInit(): void {
    this.carregar();
  }

  protected estornar(producao: Producao): void {
    if (
      this.enviando() ||
      !this.motivo().trim() ||
      (producao.precisaDeNovaData && !this.novaData())
    ) {
      return;
    }

    this.erro.set('');
    this.enviando.set(true);

    this.service
      .estornar(
        producao.id,
        this.motivo().trim(),
        producao.precisaDeNovaData ? this.novaData() : null,
      )
      .subscribe({
        next: (atualizada) => {
          this.producao.set(atualizada);
          this.aviso.mostrar('Produção estornada. Os rolos saíram do estoque.');
          this.enviando.set(false);
          this.estornando.set(false);
        },
        error: (erro: unknown) => {
          this.erro.set(mensagemDeErro(erro));
          this.enviando.set(false);
          // A recusa pode indicar que a data original deixou de estar livre.
          this.carregar();
        },
      });
  }

  private carregar(): void {
    this.service.obter(this.id()).subscribe({
      next: (producao) => this.producao.set(producao),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
