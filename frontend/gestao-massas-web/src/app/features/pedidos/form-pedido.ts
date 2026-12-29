import { CurrencyPipe, formatDate, formatNumber } from '@angular/common';
import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';

import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { AvisoService } from '../../core/layout/aviso.service';
import { novaChave } from '../../shared/chave';
import { lerInteiro, lerValor, numeroEntre } from '../../shared/numeros';
import { Produto, ProdutosService } from '../produtos/produtos.service';
import {
  DadosPedido,
  NOMES_DOS_STATUS,
  Pedido,
  PedidosService,
  temEntrega,
} from './pedidos.service';
import { SeletorCliente } from './seletor-cliente';

type LinhaForm = FormGroup<{ quantidade: FormControl<string>; preco: FormControl<string> }>;

/**
 * Cadastro e edição. Sem id na rota, é um pedido novo.
 * São poucos produtos, então todos aparecem prontos para receber a quantidade.
 */
@Component({
  selector: 'app-form-pedido',
  imports: [ReactiveFormsModule, RouterLink, CurrencyPipe, SeletorCliente],
  templateUrl: './form-pedido.html',
  styleUrl: './form-pedido.scss',
})
export class FormPedido implements OnInit {
  private readonly pedidos = inject(PedidosService);
  private readonly produtos = inject(ProdutosService);
  private readonly router = inject(Router);
  private readonly aviso = inject(AvisoService);
  private readonly fb = inject(NonNullableFormBuilder);
  private versao = 0;

  /** A mesma em todas as tentativas deste formulário, para não criar o pedido duas vezes. */
  private readonly chave = novaChave();

  readonly id = input(undefined, {
    transform: (valor: string | undefined) => (valor ? numberAttribute(valor) : undefined),
  });

  protected readonly cliente = signal<{ id: number; nome: string } | null>(null);
  protected readonly linhas = signal<{ produtoId: number; nome: string }[]>([]);
  protected readonly comEntrega = signal(false);
  protected readonly carregado = signal(false);
  protected readonly salvando = signal(false);
  protected readonly tentouSalvar = signal(false);
  protected readonly erro = signal('');

  protected readonly form = this.fb.group({
    dataPedido: [formatDate(new Date(), 'yyyy-MM-dd', 'pt-BR'), Validators.required],
    dataEntregaPrevista: ['', Validators.required],
    observacoes: [''],
    itens: new FormArray<LinhaForm>([]),
  });

  ngOnInit(): void {
    const id = this.id();

    forkJoin({
      produtos: this.produtos.listar(),
      pedido: id === undefined ? of(null) : this.pedidos.obter(id),
    }).subscribe({
      next: ({ produtos, pedido }) => this.preencher(produtos, pedido),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }

  private preencher(produtos: Produto[], pedido: Pedido | null): void {
    if (pedido && ['Entregue', 'Encerrado', 'Cancelado'].includes(pedido.status)) {
      this.erro.set(
        `Este pedido está ${NOMES_DOS_STATUS[pedido.status].toLowerCase()} e não pode ser alterado.`,
      );
      return;
    }

    for (const produto of produtos) {
      const item = pedido?.itens.find((x) => x.produtoId === produto.id);

      // Um produto inativo só aparece se já fizer parte do pedido.
      if (!produto.ativo && !item) {
        continue;
      }

      this.linhas.update((linhas) => [...linhas, { produtoId: produto.id, nome: produto.nome }]);
      this.form.controls.itens.push(
        this.fb.group({
          quantidade: this.fb.control(
            item ? String(item.quantidade) : '',
            (campo: AbstractControl<string>) =>
              campo.value ? numeroEntre(lerInteiro, 0, 100_000)(campo) : null,
          ),
          preco: this.fb.control(
            {
              value: formatNumber(item?.precoUnitario ?? produto.precoVenda, 'pt-BR', '1.2-2'),
              // Depois da primeira entrega, o preço dos itens do pedido não muda.
              disabled: !!item && !!pedido && temEntrega(pedido),
            },
            numeroEntre(lerValor, 0, 999_999.99),
          ),
        }),
      );
    }

    if (pedido) {
      this.versao = pedido.versao;
      this.comEntrega.set(temEntrega(pedido));
      this.cliente.set({ id: pedido.clienteId!, nome: pedido.clienteNome });
      this.form.patchValue({
        dataPedido: pedido.dataPedido,
        dataEntregaPrevista: pedido.dataEntregaPrevista,
        observacoes: pedido.observacoes ?? '',
      });
    }

    this.carregado.set(true);
  }

  /** Produtos com quantidade informada. */
  private itens(): DadosPedido['itens'] {
    return this.form.controls.itens.controls
      .map((linha, i) => ({
        produtoId: this.linhas()[i].produtoId,
        quantidade: lerInteiro(linha.controls.quantidade.value) ?? 0,
        precoUnitario: lerValor(linha.controls.preco.value) ?? 0,
      }))
      .filter((item) => item.quantidade > 0);
  }

  protected total(): number {
    return this.itens().reduce((soma, item) => soma + item.quantidade * item.precoUnitario, 0);
  }

  protected erroNaEntrega(): string {
    const { dataPedido, dataEntregaPrevista } = this.form.getRawValue();

    if (!dataEntregaPrevista) {
      return this.tentouSalvar() ? 'Informe a data de entrega.' : '';
    }

    return dataEntregaPrevista < dataPedido
      ? 'A entrega não pode ser antes da data do pedido.'
      : '';
  }

  protected semItens(): boolean {
    return this.itens().length === 0;
  }

  protected salvar(): void {
    if (this.salvando()) {
      return;
    }

    this.tentouSalvar.set(true);
    this.form.markAllAsTouched();
    const cliente = this.cliente();

    if (!cliente || this.form.invalid || this.erroNaEntrega() || this.semItens()) {
      return;
    }

    this.erro.set('');
    this.salvando.set(true);

    const { dataPedido, dataEntregaPrevista, observacoes } = this.form.getRawValue();
    const dados: DadosPedido = {
      clienteId: cliente.id,
      dataPedido,
      dataEntregaPrevista,
      observacoes,
      itens: this.itens(),
    };
    const id = this.id();
    const envio =
      id === undefined
        ? this.pedidos.criar({ ...dados, chave: this.chave })
        : this.pedidos.atualizar(id, { ...dados, versao: this.versao });

    envio.subscribe({
      next: (pedido) => {
        this.aviso.mostrar(`Pedido nº ${pedido.id} salvo.`);
        void this.router.navigateByUrl(`/pedidos/${pedido.id}`);
      },
      error: (erro: unknown) => {
        this.erro.set(mensagemDeErro(erro));
        this.salvando.set(false);
      },
    });
  }
}
