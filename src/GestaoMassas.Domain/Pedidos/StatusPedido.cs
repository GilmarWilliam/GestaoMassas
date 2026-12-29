namespace GestaoMassas.Domain.Pedidos;

public enum TipoPedido
{
    Encomenda,

    /// <summary>Venda feita na hora, sem cliente obrigatório. Já nasce entregue.</summary>
    Balcao
}

/// <remarks>O banco grava o nome, então novos status não alteram os pedidos existentes.</remarks>
public enum StatusPedido
{
    /// <summary>Solicitação ainda não confirmada: não gera demanda de produção.</summary>
    Pendente,
    Confirmado,

    /// <summary>Faz parte de um plano de produção em aberto.</summary>
    EmProducao,

    /// <summary>Separado e pronto para entrega. Continua gerando demanda até ser entregue.</summary>
    Pronto,

    /// <summary>Tudo o que foi pedido foi entregue.</summary>
    Entregue,

    /// <summary>Parte foi entregue e o cliente desistiu do resto.</summary>
    Encerrado,

    Cancelado
}
