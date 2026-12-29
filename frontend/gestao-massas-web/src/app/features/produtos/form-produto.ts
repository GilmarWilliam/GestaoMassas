import { formatNumber } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { PesoPipe, lerInteiro, lerValor, numeroEntre } from '../../shared/numeros';
import { ProdutosService } from './produtos.service';

/** Cadastro e edição. Sem id na rota, é um produto novo. */
@Component({
  selector: 'app-form-produto',
  imports: [ReactiveFormsModule, RouterLink, PesoPipe],
  templateUrl: './form-produto.html',
})
export class FormProduto implements OnInit {
  private readonly produtos = inject(ProdutosService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);

  readonly id = input(undefined, {
    transform: (valor: string | undefined) => (valor ? numberAttribute(valor) : undefined),
  });

  protected readonly carregado = signal(false);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');

  // Os números são digitados como texto, para aceitar vírgula e mostrar erros claros.
  protected readonly form = inject(NonNullableFormBuilder).group({
    nome: ['', [Validators.required, Validators.pattern(/\S/)]],
    peso: ['', numeroEntre(lerInteiro, 1, 1_000_000)],
    preco: ['', numeroEntre(lerValor, 0.01, 999_999.99)],
    estoqueSeguranca: ['', numeroEntre(lerInteiro, 0, 100_000)],
    ativo: [true],
  });

  ngOnInit(): void {
    const id = this.id();

    if (id === undefined) {
      this.carregado.set(true);
      return;
    }

    this.produtos.obter(id).subscribe({
      next: (produto) => {
        this.form.setValue({
          nome: produto.nome,
          peso: String(produto.pesoGramas),
          preco: formatNumber(produto.precoVenda, 'pt-BR', '1.2-2'),
          estoqueSeguranca: String(produto.estoqueSeguranca),
          ativo: produto.ativo,
        });
        this.carregado.set(true);
      },
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  protected invalido(campo: 'nome' | 'peso' | 'preco' | 'estoqueSeguranca'): boolean {
    const controle = this.form.controls[campo];
    return controle.touched && controle.invalid;
  }

  /** Peso digitado, para mostrar em kg enquanto ela preenche. */
  protected pesoInformado(): number | null {
    const { peso } = this.form.controls;
    return peso.valid ? lerInteiro(peso.value) : null;
  }

  protected salvar(): void {
    if (this.salvando()) {
      return;
    }

    this.form.markAllAsTouched();

    if (this.form.invalid) {
      return;
    }

    this.erro.set('');
    this.salvando.set(true);

    const { nome, peso, preco, estoqueSeguranca, ativo } = this.form.getRawValue();
    const dados = {
      nome,
      pesoGramas: lerInteiro(peso)!,
      precoVenda: lerValor(preco)!,
      estoqueSeguranca: lerInteiro(estoqueSeguranca)!,
    };
    const id = this.id();
    const envio =
      id === undefined
        ? this.produtos.criar(dados)
        : this.produtos.atualizar(id, { ...dados, ativo });

    envio.subscribe({
      next: (produto) => {
        this.aviso.mostrar(`Produto "${produto.nome}" salvo.`);
        void this.router.navigateByUrl('/produtos');
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.salvando.set(false);
      },
    });
  }
}
