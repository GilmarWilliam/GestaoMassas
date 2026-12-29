import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AuthService } from '../../core/auth/auth.service';
import { mensagemDeErro } from '../../core/http/mensagem-de-erro';
import { PesoPipe } from '../../shared/numeros';
import { NOMES_DOS_STATUS } from '../pedidos/pedidos.service';
import { Dashboard, DashboardService } from './dashboard.service';

/** Resumo do dia: o que está em amarelo ou vermelho precisa de atenção. */
@Component({
  selector: 'app-inicio',
  imports: [RouterLink, DatePipe, DecimalPipe, PesoPipe],
  templateUrl: './inicio.html',
  styleUrl: './inicio.scss',
})
export class Inicio implements OnInit {
  private readonly dashboard = inject(DashboardService);

  protected readonly usuario = inject(AuthService).usuario;
  protected readonly nomes = NOMES_DOS_STATUS;
  protected readonly painel = signal<Dashboard | null>(null);
  protected readonly erro = signal('');

  ngOnInit(): void {
    this.carregar();
  }

  protected carregar(): void {
    this.erro.set('');
    this.dashboard.obter().subscribe({
      next: (painel) => this.painel.set(painel),
      error: (erro: unknown) => this.erro.set(mensagemDeErro(erro)),
    });
  }
}
