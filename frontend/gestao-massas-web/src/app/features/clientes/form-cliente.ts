import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { ClientesService } from './clientes.service';

/** Cadastro e edição. Sem id na rota, é um cliente novo. */
@Component({
  selector: 'app-form-cliente',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './form-cliente.html',
})
export class FormCliente implements OnInit {
  private readonly clientes = inject(ClientesService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);

  readonly id = input(undefined, {
    transform: (valor: string | undefined) => (valor ? numberAttribute(valor) : undefined),
  });

  protected readonly carregado = signal(false);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');

  protected readonly form = inject(NonNullableFormBuilder).group({
    nome: ['', [Validators.required, Validators.pattern(/\S/)]],
    telefone: [''],
    endereco: [''],
    observacoes: [''],
    ativo: [true],
  });

  ngOnInit(): void {
    const id = this.id();

    if (id === undefined) {
      this.carregado.set(true);
      return;
    }

    this.clientes.obter(id).subscribe({
      next: (cliente) => {
        this.form.setValue({
          nome: cliente.nome,
          telefone: cliente.telefone ?? '',
          endereco: cliente.endereco ?? '',
          observacoes: cliente.observacoes ?? '',
          ativo: cliente.ativo,
        });
        this.carregado.set(true);
      },
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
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

    const { ativo, ...dados } = this.form.getRawValue();
    const id = this.id();
    const envio =
      id === undefined
        ? this.clientes.criar(dados)
        : this.clientes.atualizar(id, { ...dados, ativo });

    envio.subscribe({
      next: (cliente) => {
        this.aviso.mostrar(`Cliente "${cliente.nome}" salvo.`);
        void this.router.navigateByUrl('/clientes');
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.salvando.set(false);
      },
    });
  }
}
