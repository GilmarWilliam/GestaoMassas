import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { PesoPipe } from '../../shared/numeros';
import { Produto, ProdutosService } from './produtos.service';

@Component({
  selector: 'app-lista-produtos',
  imports: [RouterLink, CurrencyPipe, DecimalPipe, PesoPipe],
  templateUrl: './lista-produtos.html',
})
export class ListaProdutos implements OnInit {
  private readonly service = inject(ProdutosService);

  protected readonly produtos = signal<Produto[] | null>(null);
  protected readonly erro = signal('');

  ngOnInit(): void {
    this.carregar();
  }

  protected carregar(): void {
    this.erro.set('');
    this.service.listar().subscribe({
      next: (produtos) => this.produtos.set(produtos),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
