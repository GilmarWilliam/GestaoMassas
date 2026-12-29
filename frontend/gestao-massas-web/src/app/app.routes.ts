import { Routes } from '@angular/router';

import { authGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Entrar | Gestão de Massas',
    loadComponent: () => import('./features/login/login').then((m) => m.Login),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./core/layout/layout').then((m) => m.Layout),
    children: [
      {
        path: '',
        pathMatch: 'full',
        title: 'Início | Gestão de Massas',
        loadComponent: () => import('./features/inicio/inicio').then((m) => m.Inicio),
      },
      {
        path: 'pedidos',
        title: 'Pedidos | Gestão de Massas',
        loadComponent: () => import('./features/pedidos/lista-pedidos').then((m) => m.ListaPedidos),
      },
      {
        path: 'pedidos/novo',
        title: 'Novo pedido | Gestão de Massas',
        loadComponent: () => import('./features/pedidos/form-pedido').then((m) => m.FormPedido),
      },
      {
        path: 'pedidos/:id',
        title: 'Pedido | Gestão de Massas',
        loadComponent: () =>
          import('./features/pedidos/detalhe-pedido').then((m) => m.DetalhePedido),
      },
      {
        path: 'pedidos/:id/editar',
        title: 'Editar pedido | Gestão de Massas',
        loadComponent: () => import('./features/pedidos/form-pedido').then((m) => m.FormPedido),
      },
      {
        path: 'pedidos/:id/entregar',
        title: 'Registrar entrega | Gestão de Massas',
        loadComponent: () => import('./features/entregas/form-entrega').then((m) => m.FormEntrega),
      },
      {
        path: 'balcao',
        title: 'Venda de balcão | Gestão de Massas',
        loadComponent: () => import('./features/entregas/form-balcao').then((m) => m.FormBalcao),
      },
      {
        path: 'planejamento',
        title: 'Planejamento | Gestão de Massas',
        loadComponent: () =>
          import('./features/planejamento/lista-planos').then((m) => m.ListaPlanos),
      },
      {
        path: 'planejamento/novo',
        title: 'Planejar produção | Gestão de Massas',
        loadComponent: () => import('./features/planejamento/form-plano').then((m) => m.FormPlano),
      },
      {
        path: 'planejamento/configuracao',
        title: 'Dias de produção | Gestão de Massas',
        loadComponent: () =>
          import('./features/planejamento/form-configuracao').then((m) => m.FormConfiguracao),
      },
      {
        path: 'planejamento/:id',
        title: 'Plano | Gestão de Massas',
        loadComponent: () =>
          import('./features/planejamento/detalhe-plano').then((m) => m.DetalhePlano),
      },
      {
        path: 'planejamento/:id/ajustar',
        title: 'Ajustar plano | Gestão de Massas',
        loadComponent: () => import('./features/planejamento/form-plano').then((m) => m.FormPlano),
      },
      {
        path: 'producao',
        title: 'Produção | Gestão de Massas',
        loadComponent: () =>
          import('./features/producao/lista-producoes').then((m) => m.ListaProducoes),
      },
      {
        path: 'producao/nova',
        title: 'Registrar produção | Gestão de Massas',
        loadComponent: () =>
          import('./features/producao/form-producao').then((m) => m.FormProducao),
      },
      {
        path: 'producao/:id',
        title: 'Produção | Gestão de Massas',
        loadComponent: () =>
          import('./features/producao/detalhe-producao').then((m) => m.DetalheProducao),
      },
      {
        path: 'estoque',
        title: 'Estoque | Gestão de Massas',
        loadComponent: () =>
          import('./features/estoque/consulta-estoque').then((m) => m.ConsultaEstoque),
      },
      {
        path: 'estoque/:produtoId/lancar',
        title: 'Ajustar estoque | Gestão de Massas',
        loadComponent: () =>
          import('./features/estoque/form-lancamento').then((m) => m.FormLancamento),
      },
      { path: 'relatorios', pathMatch: 'full', redirectTo: 'relatorios/pedidos' },
      {
        path: 'relatorios/pedidos',
        title: 'Relatório de pedidos | Gestão de Massas',
        loadComponent: () =>
          import('./features/relatorios/relatorio-pedidos').then((m) => m.RelatorioPedidos),
      },
      {
        path: 'relatorios/producao',
        title: 'Relatório de produção | Gestão de Massas',
        loadComponent: () =>
          import('./features/relatorios/relatorio-producao').then((m) => m.RelatorioProducao),
      },
      {
        path: 'relatorios/movimentacoes',
        title: 'Relatório de movimentações | Gestão de Massas',
        loadComponent: () =>
          import('./features/relatorios/relatorio-movimentacoes').then(
            (m) => m.RelatorioMovimentacoes,
          ),
      },
      {
        path: 'relatorios/estoque',
        title: 'Relatório de estoque | Gestão de Massas',
        loadComponent: () =>
          import('./features/relatorios/relatorio-estoque').then((m) => m.RelatorioEstoque),
      },
      {
        path: 'clientes',
        title: 'Clientes | Gestão de Massas',
        loadComponent: () =>
          import('./features/clientes/lista-clientes').then((m) => m.ListaClientes),
      },
      {
        path: 'clientes/novo',
        title: 'Novo cliente | Gestão de Massas',
        loadComponent: () => import('./features/clientes/form-cliente').then((m) => m.FormCliente),
      },
      {
        path: 'clientes/:id',
        title: 'Editar cliente | Gestão de Massas',
        loadComponent: () => import('./features/clientes/form-cliente').then((m) => m.FormCliente),
      },
      {
        path: 'produtos',
        title: 'Produtos | Gestão de Massas',
        loadComponent: () =>
          import('./features/produtos/lista-produtos').then((m) => m.ListaProdutos),
      },
      {
        path: 'produtos/novo',
        title: 'Novo produto | Gestão de Massas',
        loadComponent: () => import('./features/produtos/form-produto').then((m) => m.FormProduto),
      },
      {
        path: 'produtos/:id',
        title: 'Editar produto | Gestão de Massas',
        loadComponent: () => import('./features/produtos/form-produto').then((m) => m.FormProduto),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
