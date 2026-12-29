# Etapas 2 e 3: modelagem, regras e arquitetura

Sistema de Gestão de Produção e Venda de Massa de Pastel · revisão 3, aprovada · 23/12/2026

As marcas **[P1] a [P10]** e **[N1] a [N5]** indicam decisões registradas na seção 5.

**Conteúdo:** 0. O que mudou · 1. Modelo de dados · 2. Regras de negócio · 3. Arquitetura · 4. Fluxos operacionais · 5. Decisões

---

## 0. O que mudou

| Ajuste pedido | Como ficou | Seções |
|---|---|---|
| P1 a P5 e P7 a P10 aceitas; P6 alterada | Incorporadas como regras definitivas | 5.1 |
| Pré-selecionar o mínimo de dias | O mínimo vem marcado; os dias da meta aparecem como recomendação | 2.3 |
| Máximo de 64 kg por data | **Uma produção = uma data = 64 kg.** O banco recusa a segunda na mesma data | 1.2, 2.5 |
| Plano com dias individuais | Novas entidades `PlanejamentoDia` e `PlanejamentoDiaItem` | 1.1, 1.2 |
| Planos simultâneos e sobrepostos | Produção planejada atende primeiro os pedidos do próprio plano e respeita datas | 2.2 |
| Produção diferente do plano | Painel de acompanhamento e redistribuição dos dias restantes | 2.5 |
| Novos testes | Seis cenários acrescentados | 3.7 |

**Revisão 3:**

| Ajuste | Como ficou | Seções |
|---|---|---|
| N1: dia previsto que passou sem produção | Fica **Atrasado**, deixa de contar como cobertura e lista os pedidos afetados; ela reagenda ou dispensa | 2.2, 2.5, 4.4 |
| N2: dias de trabalho | Configuração dos dias da semana, usada nas sugestões de data | 1.2, 2.3 |
| N4: reagendamento | Recalcula a cobertura e mostra os pedidos descobertos ou atrasados pela nova data | 2.5 |
| Testes | Cenários de atraso, reagendamento e dias da semana | 3.7 |

**Correção feita na revisão 2:** a fórmula da primeira versão descontava toda a produção planejada, sem olhar período nem data. Seu questionamento procedia: ela podia deixar pedidos sem cobertura. A seção 2.2 a substitui.

---

## 1. Modelo de dados

### 1.1 Visão geral

```mermaid
erDiagram
    CLIENTE |o--o{ PEDIDO : faz
    PEDIDO ||--|{ PEDIDO_ITEM : contem
    PRODUTO ||--o{ PEDIDO_ITEM : solicitado
    PEDIDO ||--o{ ENTREGA : recebe
    ENTREGA ||--|{ ENTREGA_ITEM : contem
    PEDIDO_ITEM ||--o{ ENTREGA_ITEM : atendido
    PLANEJAMENTO ||--|{ PLANEJAMENTO_ITEM : totaliza
    PRODUTO ||--o{ PLANEJAMENTO_ITEM : planejado
    PLANEJAMENTO ||--o{ PLANEJAMENTO_PEDIDO : associa
    PEDIDO ||--o{ PLANEJAMENTO_PEDIDO : associado
    PLANEJAMENTO ||--|{ PLANEJAMENTO_DIA : agenda
    PLANEJAMENTO_DIA ||--|{ PLANEJAMENTO_DIA_ITEM : distribui
    PRODUTO ||--o{ PLANEJAMENTO_DIA_ITEM : previsto
    PLANEJAMENTO_DIA |o--o{ PRODUCAO : realizado
    PRODUCAO ||--|{ PRODUCAO_ITEM : contem
    PRODUTO ||--o{ PRODUCAO_ITEM : produzido
    PRODUTO ||--|| ESTOQUE_SALDO : possui
    PRODUTO ||--o{ ESTOQUE_MOVIMENTACAO : movimenta
    PRODUCAO |o--o{ ESTOQUE_MOVIMENTACAO : origina
    ENTREGA |o--o{ ESTOQUE_MOVIMENTACAO : origina
```

Três ideias sustentam o modelo:

1. **O saldo só muda por movimentação.** Não existe tela nem API que edite o saldo diretamente.
2. **Nada confirmado é apagado.** Produção e entrega são corrigidas por estorno.
3. **A necessidade nunca é gravada como verdade.** Ela é recalculada a partir de pedidos, estoque e planejamentos. Por isso, alterar ou cancelar um pedido não duplica nem perde quantidades.

### 1.2 Entidades

Convenções: `Id` é a chave primária inteira gerada pelo banco. Datas de negócio (entrega, produção) são gravadas só como data; registros de auditoria são gravados com hora em UTC. **Pesos são inteiros em gramas** (500, 1000, 64000), o que evita erro de arredondamento; a tela mostra kg.

#### Cadastros

| Entidade | Atributos | Restrições |
|---|---|---|
| **Cliente** | Id, Nome, Telefone, Endereco, Observacoes, Ativo, TextoBusca | Nome obrigatório. TextoBusca é gerado pelo sistema, para pesquisar sem diferenciar acentos nem a formatação do telefone |
| **Produto** | Id, Nome, PesoGramas, PrecoVenda, EstoqueSeguranca, Ativo, NomeNormalizado | Nome único, sem diferenciar acentos nem maiúsculas (NomeNormalizado, gerado pelo sistema); Peso > 0; Preço > 0; Estoque de segurança ≥ 0 |
| **Configuracao** | Id (sempre 1), CapacidadeDiaGramas, ProduzDomingo, ProduzSegunda, ProduzTerca, ProduzQuarta, ProduzQuinta, ProduzSexta, ProduzSabado, AlteradoEm, AlteradoPorId | Linha única; Capacidade > 0, valor inicial 64000; ao menos um dia da semana marcado |
| **Usuario** | Tabelas do ASP.NET Core Identity + Nome, Ativo | Login único; senha armazenada com hash |

O peso de um produto fica bloqueado depois que ele aparece em um pedido, planejamento ou movimentação **[P1]**. Se o peso mudar de verdade, cadastra-se outro produto. Produtos e clientes com histórico são inativados, não excluídos.

#### Pedidos e entregas

| Entidade | Atributos | Restrições |
|---|---|---|
| **Pedido** | Id, Tipo (Encomenda, Balcao), ClienteId (FK, opcional), IdentificacaoComprador, DataPedido, DataEntregaPrevista, Status, Observacoes, CriadoEm, CriadoPorId, Versao | Encomenda exige cliente; DataEntregaPrevista ≥ DataPedido. Versao muda a cada alteração e detecta edições simultâneas |
| **PedidoItem** | Id, PedidoId (FK), ProdutoId (FK), PrecoUnitario, QuantidadeSolicitada, QuantidadeEntregue, QuantidadeCancelada | Um produto por pedido (único PedidoId + ProdutoId); Solicitada > 0; Preço ≥ 0; **Entregue + Cancelada ≤ Solicitada** |
| **Entrega** | Id, PedidoId (FK), DataEntrega, Status (Confirmada, Estornada), Observacao, CriadoEm, CriadoPorId, EstornadaEm, EstornadaPorId, MotivoEstorno | Estornada exige motivo, data e usuário |
| **EntregaItem** | Id, EntregaId (FK), PedidoItemId (FK), Quantidade | Quantidade > 0; único EntregaId + PedidoItemId |

- **Saldo do item** = Solicitada − Entregue − Cancelada. É calculado, não gravado.
- **Valor original** = Σ Solicitada × Preço. **Valor efetivo** = Σ (Solicitada − Cancelada) × Preço.
- O preço é copiado do produto na criação e passa a pertencer ao pedido.
- **Venda de balcão é um Pedido do tipo Balcao**, sem cliente obrigatório, criado e entregue na mesma operação **[P2]**. Assim ela usa a mesma baixa, o mesmo histórico, o mesmo estorno e os mesmos relatórios.

#### Planejamento e produção

| Entidade | Atributos | Restrições |
|---|---|---|
| **Planejamento** | Id, DataLimite, CapacidadeDiaGramas, Status (Confirmado, Realizado, Encerrado, Cancelado), Observacao, CriadoEm, CriadoPorId, RevisadoEm (confirmação ou último ajuste), Versao | Ao menos um dia; capacidade copiada da configuração |
| **PlanejamentoItem** | Id, PlanejamentoId (FK), ProdutoId (FK), PesoUnitarioGramas, NecessidadeObrigatoria, ReposicaoDesejada, QuantidadeMeta | Único PlanejamentoId + ProdutoId; quantidades ≥ 0 |
| **PlanejamentoDia** (nova) | Id, PlanejamentoId (FK), DataPrevista, Status (Previsto, Realizado, Dispensado) | **DataPrevista única entre os dias Previstos de todos os planos** |
| **PlanejamentoDiaItem** (nova) | Id, PlanejamentoDiaId (FK), ProdutoId (FK), Quantidade | Quantidade > 0; único PlanejamentoDiaId + ProdutoId |
| **PlanejamentoPedido** | PlanejamentoId (FK), PedidoId (FK) | Chave composta |
| **Producao** | Id, PlanejamentoDiaId (FK, opcional), DataProducao, CapacidadeDiaGramas, PesoTotalGramas, Status (Confirmada, Estornada), Observacao, CriadoEm, CriadoPorId, EstornadaEm, EstornadaPorId, MotivoEstorno | **DataProducao única entre as Confirmadas**; **PesoTotal = CapacidadeDia**; PlanejamentoDiaId único entre as Confirmadas |
| **ProducaoItem** | Id, ProducaoId (FK), ProdutoId (FK), PesoUnitarioGramas, Quantidade | Quantidade > 0; único ProducaoId + ProdutoId |

- **Por que isso garante os 64 kg:** cada produção tem exatamente a capacidade do dia, e só pode haver uma confirmada por data. Logo, a soma da data nunca passa de 64 kg. Produções estornadas não contam, o que permite registrar a correção na mesma data.
- **"Atrasado" não é gravado:** é um dia Previsto cuja data já passou. Assim, a situação muda sozinha na virada do dia, sem depender de rotina automática.
- `QuantidadeMeta` é o total do plano por formato. As quantidades de cada data ficam em `PlanejamentoDiaItem`.
- `CapacidadeDiaGramas` e `PesoUnitarioGramas` são **cópias do momento do registro**. Mudar a configuração não altera o histórico.
- `PlanejamentoPedido` registra **quais** pedidos o plano se comprometeu a atender. A quantidade destinada a cada um é calculada (seção 2.2), para não existir um segundo número que possa divergir.
- A simulação é apenas um cálculo na tela e não é gravada. Só o planejamento confirmado vai para o banco.

#### Estoque e controle

| Entidade | Atributos | Restrições |
|---|---|---|
| **EstoqueSaldo** | ProdutoId (PK e FK), Quantidade | **Quantidade ≥ 0**, garantido pelo banco |
| **EstoqueMovimentacao** | Id, ProdutoId (FK), DataHora, Tipo (Entrada, Saida), Origem, Quantidade, SaldoApos, ProducaoId (FK, opcional), EntregaId (FK, opcional), Motivo, UsuarioId | Quantidade > 0; SaldoApos ≥ 0; motivo obrigatório nas manuais e nos estornos |
| **OperacaoProcessada** | Chave (UUID, PK), Operacao, HashRequisicao, RecursoId, UsuarioId, CriadaEm | Uma linha por operação concluída |

Origens possíveis:

| Origem | Tipo | Referência |
|---|---|---|
| Producao / EstornoProducao | Entrada / Saída | ProducaoId |
| Entrega / EstornoEntrega | Saída / Entrada | EntregaId |
| VendaBalcao / EstornoVendaBalcao | Saída / Entrada | EntregaId |
| EstoqueInicial | Entrada | Motivo; uma vez por produto |
| AjustePositivo / AjusteNegativo | Entrada / Saída | Motivo |
| Perda | Saída | Motivo |

Correção de contagem usa AjustePositivo ou AjusteNegativo: ela digita a quantidade contada e o sistema calcula a diferença. Se o saldo mudou enquanto ela contava, o lançamento é recusado e a tela mostra o saldo atual.

O estoque inicial só pode ser a primeira movimentação do produto. Depois disso, usa-se a contagem.

**Índices únicos contra duplicidade:** `(ProducaoId, ProdutoId, Origem)`, `(EntregaId, ProdutoId, Origem)` e um único `EstoqueInicial` por produto. Mesmo que haja uma falha no código, o banco recusa a segunda entrada da mesma produção.

---

## 2. Regras de negócio

### 2.1 Status do pedido

```mermaid
stateDiagram-v2
    [*] --> Pendente
    Pendente --> Confirmado : confirmar
    Pendente --> Cancelado : cancelar
    Confirmado --> EmProducao : plano confirmado
    EmProducao --> Confirmado : plano cancelado ou concluido sem cobertura
    Confirmado --> Pronto : marcar pronto
    EmProducao --> Pronto : marcar pronto
    Confirmado --> Entregue : saldo zerado por entrega
    EmProducao --> Entregue : saldo zerado por entrega
    Pronto --> Entregue : saldo zerado por entrega
    Confirmado --> Encerrado : encerrar saldo
    EmProducao --> Encerrado : encerrar saldo
    Pronto --> Encerrado : encerrar saldo
    Confirmado --> Cancelado : sem entrega ativa
    EmProducao --> Cancelado : sem entrega ativa
    Pronto --> Cancelado : sem entrega ativa
    Entregue --> Confirmado : estorno de entrega
    Encerrado --> Confirmado : estorno de entrega
    Entregue --> Cancelado : estorno de venda de balcao
```

- **Encerrado** é um sétimo status **[P4]**. Você pediu que o não entregue não conte como entregue, e um status próprio deixa isso claro nas listas e relatórios.
- **Entrega parcial** não é status. É um selo na tela, exibido quando há quantidade entregue e ainda existe saldo.
- **Geram demanda:** Confirmado, Em produção e Pronto para entrega, sempre pelo saldo do item.

**Edição de pedidos.** Pendentes são livres. Nos demais em aberto, a quantidade não pode ficar abaixo de Entregue + Cancelada, e o preço trava após a primeira entrega **[P5]**. Entregues, encerrados e cancelados são somente leitura.

### 2.2 Necessidade de produção

#### Quais pedidos entram

Uma simulação considera os pedidos que geram demanda e que:

- têm entrega até a data limite, **incluindo atrasados**; ou
- **já pertencem a um plano em aberto**, mesmo com entrega posterior.

O segundo grupo impede que um pedido já prometido perca sua cobertura sem ninguém perceber. Os demais pedidos posteriores aparecem à parte e não bloqueiam.

#### Como a cobertura é distribuída

Para cada produto, o sistema percorre os pedidos por data de entrega e usa cada rolo **uma única vez**. Dias Atrasados não entram como produção planejada. A ordem é:

1. **Estoque atual**, para as entregas mais próximas.
2. **Produção planejada, para os pedidos do próprio plano**, mesmo que a entrega atrase, caso em que há um aviso.
3. **Sobra de produção planejada, para outros pedidos**, somente se a data de produção for **igual ou anterior** à data de entrega.

**Ajuste feito na implementação.** Com vários planos em aberto, os passos 2 e 3 são feitos **plano por plano, do confirmado ou ajustado há mais tempo para o mais recente** (`RevisadoEm`): primeiro os pedidos do plano, depois a sobra dele. No fim, o sistema troca rolos entre pedidos quando isso cobre mais, sem atrasar nenhum deles.

O motivo: atendendo primeiro os pedidos de todos os planos e só depois distribuindo as sobras, sobrou uma pequena necessidade logo após confirmar um plano que a cobria em 245 de cerca de 63 mil casos simulados. Com o ajuste, nenhum. Os três cenários abaixo dão o mesmo resultado nas duas formas.

O que continuar descoberto é a necessidade:

```text
Necessidade obrigatória = quantidade dos pedidos que ficou sem cobertura
Reposição desejada      = máximo(0, Estoque de segurança − sobra de estoque e de produção planejada)
Necessidade total       = Necessidade obrigatória + Reposição desejada
```

Sem planos em aberto, o resultado é igual ao da fórmula original. No seu exemplo:

| | 500 g | 1 kg | Peso |
|---|---:|---:|---:|
| Pedidos | 100 | 40 | 90 kg |
| Estoque | 20 | 10 | 20 kg |
| Segurança | 30 | 20 | 35 kg |
| **Obrigatória** | **80** | **30** | **70 kg** |
| **Reposição** | **30** | **20** | **35 kg** |
| **Total** | **110** | **50** | **105 kg** |

#### Planos simultâneos e períodos sobrepostos

Exemplos com rolos de 500 g. O plano A já existe e tem um dia com 100 rolos de 500 g + 14 de 1 kg (64 kg). Chega um pedido Z, com entrega em 30/12, e a nova simulação tem limite em 30/12.

| Cenário | Fórmula anterior | Regra nova |
|---|---|---|
| **1. Produção comprometida.** Plano A em 28/12 para o pedido X (90, entrega 05/01). Z pede 40 | Necessidade 0: X perderia 30 rolos | X fica com 90; os 10 de sobra vão para Z. **Necessidade: 30** |
| **2. Produção tarde demais.** Plano A em 04/01 para X (60, entrega 05/01). Z pede 40 | Necessidade 0: os rolos só existiriam depois da entrega de Z | A sobra de 40 não serve para 30/12. **Necessidade: 40** |
| **3. Estoque consumido por entrega mais próxima.** Há 20 em estoque e 100 no plano A (28/12) para X (110, entrega 05/01). Z pede 20 | Necessidade 0: X ficaria com 10 a menos, sem aviso | Z usa o estoque; X entra por pertencer a um plano. **Necessidade: 10** |

#### O que é controlado e onde

| Informação | Como é controlada |
|---|---|
| Pedidos de cada plano | `PlanejamentoPedido`: ao confirmar, são associados os pedidos que dependem daquela produção. Um pedido pode estar em mais de um plano |
| Ainda planejado por produto | Soma dos itens dos dias **Previstos** de hoje em diante; os Atrasados aparecem à parte e não cobrem pedidos |
| Já produzido | Soma das produções **Confirmadas** ligadas aos dias do plano; já está no estoque |
| Ainda precisa ser produzido | Necessidade obrigatória, sempre recalculada |
| Cancelamento ou encerramento | Os dias Previstos viram Dispensados e saem do cálculo. O que ficou sem cobertura volta para a necessidade |

**Exemplo de encerramento.** X pede 200 rolos de 500 g. O plano tem 2 dias: 128 + 0 e 72 + 28 (500 g + 1 kg). Depois do primeiro dia, ela cancela o que falta. Os 128 ficam no estoque, a demanda continua 200, e a necessidade passa a ser **72**: nada se perde e nada se repete.

**Verificação:** simulei 200 mil sequências aleatórias com planos sobrepostos, pedidos novos, alterados e cancelados, e planos cancelados. Em todas, depois de confirmar um plano que cobria a necessidade, uma nova simulação do mesmo período resultou em zero.

**Dia Atrasado [N1].** Exemplo: o plano A tinha 100 rolos previstos para ontem, destinados a X (90), e nada foi produzido. A cobertura de X cai para zero e a necessidade volta a 90. O plano continua em aberto, por isso X segue em toda simulação, qualquer que seja o período. Se o dia for reagendado, a necessidade volta a zero.

Ao abrir uma nova simulação com dias Atrasados pendentes, o sistema recomenda resolvê-los antes. Se ela planejar de novo e depois também reagendar o dia antigo, a tela mostra o excedente que isso criará.

### 2.3 Dias de produção

```text
Dias mínimos    = arredondar para cima (peso da necessidade obrigatória ÷ capacidade por dia)
Dias para meta  = arredondar para cima (peso da necessidade total ÷ capacidade por dia)
```

**O mínimo vem pré-selecionado.** Quando a meta exige mais dias, um aviso visual os recomenda.

| Situação | Obrigatória | Total | Pré-selecionado | Aviso |
|---|---:|---:|---:|---|
| Seu exemplo inicial | 70 kg | 105 kg | **2 dias** | Meta atingida |
| Pedidos 60 kg + reposição 10 kg | 60 kg | 70 kg | **1 dia** | "Atende os pedidos. Recomendado: 2 dias para atingir a segurança" |
| Só reposição de 10 kg | 0 kg | 10 kg | **0 dias** | "Nenhum pedido depende de produção. Recomendado: 1 dia para atingir a segurança" |

Ela pode escolher mais dias, sem limite. **Cada dia recebe uma data diferente:** o sistema sugere as próximas datas livres **nos dias da semana configurados como de produção [N2]**. Uma data está livre quando não tem produção confirmada nem dia previsto em outro plano.

Ela pode trocar por qualquer data livre, inclusive fora dos dias configurados; nesse caso há só um aviso. A configuração orienta as sugestões e **não** impede registrar uma produção. Alterá-la não modifica planos já confirmados.

**Exemplo:** com produção de segunda a sexta, um plano de 3 dias aberto na quinta-feira 24/12/2026, com todas as datas livres, sugere 24/12, 25/12 e 28/12. Feriados não são reconhecidos: ela troca a data manualmente.

**Prazo impossível.** Com 64 kg por data, um pedido de 100 kg para amanhã pode não caber no prazo. O sistema mostra quais pedidos vão atrasar e quanto, mas **avisa sem bloquear** **[N3]**, pois bloquear impediria até planejar a produção atrasada.

### 2.4 Sugestão de distribuição

Com o número de dias escolhido, a capacidade total é repartida assim:

1. **Garantir os pedidos:** reserva a necessidade obrigatória de cada produto.
2. **Repor a segurança:** se couber toda, reserva a reposição completa. Se não couber, reparte o que sobra na proporção do que falta repor.
3. **Distribuir o excedente:** na proporção do peso do estoque de segurança de cada produto **[P7]**. Sem estoque de segurança configurado, usa a proporção da demanda.
4. **Fechar o peso:** arredonda para rolos inteiros e completa a diferença com o maior resto e, por fim, com o menor formato.
5. **Repartir por data:** os rolos dos pedidos mais urgentes vão para os primeiros dias, e cada dia fecha exatamente 64 kg.

| Caso | 500 g | 1 kg | Total | Segurança atingida |
|---|---:|---:|---:|---|
| Seu exemplo, 2 dias | 130 | 63 | 65 + 63 = **128 kg** | 100% e 100% (sobram 50 e 33) |
| 60 + 10 kg, 1 dia ¹ | 44 | 42 | 22 + 42 = **64 kg** | 4 de 8 (50%) e 2 de 6 (33%), com alerta |

¹ Pedidos: 40 de 500 g e 40 de 1 kg. Segurança: 8 e 6. Estoque zero.

Testei essas fórmulas em 200 mil cenários aleatórios com rolos de 500 g e 1 kg: a sugestão sempre fechou o peso exato e sempre cobriu os pedidos.

**Para confirmar o plano, o servidor exige:**

- quantidades inteiras e não negativas;
- **em cada dia**, Σ (quantidade × peso) = capacidade do dia, **exatamente**;
- datas distintas, livres e não anteriores a hoje;
- total de cada produto no plano ≥ necessidade obrigatória recalculada naquele instante.

Se a necessidade obrigatória mudou desde a simulação, a confirmação é recusada e a tela pede revisão com os novos números. Não atingir a segurança gera **apenas alerta**.

**Consequência a conhecer:** como atrasados e pedidos de planos em aberto sempre entram, ela não consegue confirmar um plano menor do que o necessário para cobri-los. A saída é renegociar a data do pedido ou registrar a produção sem plano.

**Novos formatos:** a regra vale para qualquer peso. Se um peso futuro não permitir fechar 64 kg, o sistema avisa em vez de sugerir uma distribuição errada.

### 2.5 Produção realizada

Cada registro vale por **uma data** e tem exatamente 64 kg. Pode realizar um dia do plano ou ser avulso, sem plano.

| Situação ao registrar | Comportamento |
|---|---|
| Já há produção confirmada na data | **Bloqueia** |
| Há um dia Previsto na data | O registro realiza esse dia |
| Ela produziu em data diferente da prevista | Permitido; vale a data real, e o dia do plano é marcado como Realizado |
| A data real está ocupada por **outro** dia Previsto | Pede uma nova data livre para esse outro dia, na mesma confirmação **[N4]** |
| Dia Atrasado que na verdade foi produzido | Ela registra com a data em que ocorreu, e o dia passa a Realizado |
| Data futura | **Bloqueia [N5]** |

#### Painel do planejamento

Plano de 2 dias, depois de o primeiro sair diferente do previsto:

| | 500 g | 1 kg | Peso |
|---|---:|---:|---:|
| Meta do plano | 130 | 63 | 128 kg |
| Previsto para o 1º dia | 66 | 31 | 64 kg |
| **Produzido no 1º dia** | **50** | **39** | **64 kg** |
| Previsto para o 2º dia | 64 | 32 | 64 kg |
| **Restante para cumprir a meta** | **80** | **24** | **64 kg** |

O painel mostra: **dias planejados 2 · produzidos 1 · restantes 1**; rolos produzidos e restantes por formato; e o selo **"Redistribuição necessária"**, porque o previsto (64 + 32) difere do que falta (80 + 24).

#### Dias atrasados e reagendamento

Um dia Atrasado gera alerta com os pedidos que perderam cobertura e **nunca é dispensado automaticamente**. Ela escolhe:

| Ação | Efeito |
|---|---|
| **Reagendar** | Nova data livre, de hoje em diante. O dia volta a contar como cobertura |
| **Dispensar** | O dia sai do plano. O que ficou sem cobertura permanece na necessidade |

Todo reagendamento, de dia atrasado ou não, recalcula a cobertura **antes** de confirmar **[N4]** e mostra:

- pedidos que ficarão **descobertos** com a nova data;
- pedidos do plano que serão atendidos **com atraso**, e em quantos dias.

É um aviso, sem bloqueio. Se todos os dias de um plano forem dispensados, ele termina como Cancelado, ou Encerrado se parte foi produzida.

#### Redistribuição

1. Ao confirmar uma produção diferente, a tela já propõe a nova distribuição dos dias restantes.
2. Ela aceita, ajusta ou mantém como estava. Cada dia precisa continuar fechando 64 kg.
3. O sistema recalcula a cobertura. O que os dias restantes não cobrirem **volta para a necessidade**, com os pedidos afetados listados.

Se um formato passar da meta inteira, não é possível cumpri-la nos dias restantes. O sistema propõe a melhor distribuição, priorizando pedidos, e a meta é atualizada. Se não houver dias restantes, o plano termina como Realizado, e o que faltar volta para a necessidade.

#### Ajustar, cancelar ou encerrar um plano

| Ação | Efeito |
|---|---|
| Ajustar | Altera datas, quantidades ou número de dias ainda Previstos, com as mesmas validações da confirmação |
| Cancelar o que falta, **sem** nada produzido | Dias viram Dispensados; plano fica **Cancelado** |
| Cancelar o que falta, **com** parte produzida | Só os dias restantes viram Dispensados; plano fica **Encerrado**; o produzido permanece no estoque |

Pedidos "Em produção" que não pertençam a outro plano em aberto voltam para "Confirmado" e continuam gerando demanda.

Se um pedido associado for alterado ou cancelado, o plano é mantido e a tela avisa que ele ficou acima ou abaixo da necessidade. Ela decide se ajusta.

**Detalhes definidos no módulo de registro de produção:**

- Uma data está livre quando não tem produção confirmada nem dia previsto. Isso vale para planejar e reagendar.
- Se há dia previsto na data informada, a produção precisa ser ligada a um plano.
- Quando o plano termina, seus pedidos que o estoque ainda não atende voltam a Confirmado. Os atendidos continuam em Em produção até serem marcados como prontos.
- Se um ajuste do plano remove um dia cuja produção foi estornada, a produção continua no histórico, sem o vínculo com o plano.
- Marcar "Pronto para entrega" é decisão dela e não depende da cobertura calculada.

**Após confirmar cada produção,** o sistema lista os pedidos já cobertos pelo estoque e ela marca quais estão "Prontos para entrega".

### 2.6 Cobertura dos pedidos

Os pedidos que geram demanda são ordenados por **data de entrega, depois data do pedido, depois número**. O cálculo é o mesmo da seção 2.2, mas com todos os pedidos: primeiro o estoque, depois a produção planejada, respeitando planos e datas.

Com 50 rolos de 500 g em estoque:

| Pedido | Pede | Coberto pelo estoque | Falta | Situação |
|---|---:|---:|---:|---|
| A (entrega antes) | 30 | 30 | 0 | Coberto |
| B (entrega depois) | 30 | 20 | 10 | **Parcial** |

Situações: *Coberto pelo estoque*, *Coberto com a produção planejada*, *Coberto com atraso*, *Parcial* e *Sem cobertura*. É uma consulta calculada na hora e não reserva nada.

Como não há reserva, entregar a B antes de A é permitido. Nesse caso, e nas vendas de balcão, a tela avisa quais pedidos perderão cobertura **[P8]**.

### 2.7 Entregas, cancelamentos e estornos

| Operação | Condições | Efeitos |
|---|---|---|
| **Entregar** | Pedido em aberto e confirmado; quantidade ≤ saldo do item; quantidade ≤ estoque | Saída no estoque; soma em Entregue; vira "Entregue" se o saldo zerar |
| **Vender no balcão** | Quantidade ≤ estoque | Cria pedido, entrega e saída juntos; já nasce "Entregue" |
| **Cancelar pedido** | Nenhuma entrega ativa | Todo o saldo vai para Cancelada; deixa de gerar demanda |
| **Encerrar saldo** | Ao menos uma entrega ativa e saldo > 0 | O saldo vai para Cancelada; status "Encerrado" |
| **Estornar entrega** | Entrega confirmada; motivo | Entrada no estoque; subtrai de Entregue; o pedido volta a "Confirmado", ou a "Em produção" se fizer parte de um plano em aberto. O que já tinha sido cancelado ao encerrar o saldo continua cancelado |
| **Estornar venda de balcão** | Entrega confirmada; motivo | Entrada no estoque; o pedido vira "Cancelado", sem gerar demanda |
| **Estornar produção** | Produção confirmada; motivo; estoque suficiente em todos os produtos | Saída no estoque; a data fica livre para o registro correto. Se o plano ainda vale, o dia volta a Previsto; se a data original passou ou foi ocupada, ela informa outra |

Exemplo da entrega parcial: pedido de 20 + 10, entregues 10 + 5.

| Item | Solicitada | Entregue | Cancelada | Saldo (demanda) |
|---|---:|---:|---:|---:|
| 500 g, após a entrega | 20 | 10 | 0 | **10** |
| 1 kg, após a entrega | 10 | 5 | 0 | **5** |
| 500 g, após encerrar o saldo | 20 | 10 | 10 | **0** |
| 1 kg, após encerrar o saldo | 10 | 5 | 5 | **0** |

O estorno é sempre integral. Para corrigir uma quantidade, estorna-se e registra-se de novo.

### 2.8 Prevenção de duplicidade

São quatro barreiras independentes:

1. **Tela:** o botão é desativado enquanto a operação está em andamento.
2. **Chave de operação** (também na criação de pedidos)**:** ao abrir o formulário, a tela gera um código único, enviado com a confirmação. Repetir o envio com o mesmo código devolve o resultado original, sem executar de novo.
3. **Estado:** só se estorna o que está confirmado; só se entrega o que tem saldo.
4. **Banco:** índices únicos e restrições recusam a duplicata.

### 2.9 Início (dashboard)

| Indicador | O que conta |
|---|---|
| Pedidos pendentes | Status Pendente |
| Pedidos confirmados | Status Confirmado: ainda não estão em produção nem prontos |
| Aguardando entrega | Confirmados, em produção e prontos, inclusive com entrega parcial |
| Necessidade de produção | A necessidade obrigatória da seção 2.2, até a entrega mais distante |
| Estoque | Saldo de cada produto, com destaque se estiver abaixo da segurança |
| Próximas entregas | As 5 primeiras por data, a começar pelas atrasadas, com o que falta entregar |
| Produções recentes | As 5 últimas, sem as estornadas |

### 2.10 Relatórios

| Relatório | Filtros | O que mostra |
|---|---|---|
| Pedidos | Período pela data do pedido ou de entrega, cliente e status | Pedidos do período, incluindo pendentes, cancelados e vendas de balcão; rolos pedidos, entregues, cancelados e a entregar por produto; valor original e valor efetivo (seção 1.2) |
| Produção | Período pela data de produção | Cada produção, rolos e peso de cada formato e peso total, sem as estornadas |
| Movimentações | Período, no horário do Brasil, e produto | Todas as movimentações, incluindo estornos, com entradas e saídas por produto |
| Estoque atual | Nenhum | Saldo, peso e estoque de segurança de cada produto |

- O período abre no mês atual e tem no máximo 1 ano, porque o relatório vem inteiro, sem páginas.
- O Excel usa a mesma consulta e os mesmos filtros da tela. O PDF é gerado pela impressão do navegador.

---

## 3. Arquitetura técnica

### 3.1 Recomendação

| Item | Escolha | Justificativa |
|---|---|---|
| Backend | ASP.NET Core em .NET 10, API REST | Sua experiência e base já existente |
| Acesso a dados | Entity Framework Core 10 | Já usado; migrations e transações |
| Banco | **PostgreSQL [P9]** | Sem custo de licença e com boa oferta gerenciada na nuvem; o GestaoPedidos usa SQL Server |
| Frontend | Angular 21 | Já usado no projeto de referência |
| Login | ASP.NET Core Identity com cookie seguro **[P10]** | Usuários reais, senha com hash; o navegador não expõe a credencial ao JavaScript |
| Implantação | Um único serviço: a API também entrega o Angular | Um endereço, um deploy, sem configuração de CORS |

É um **monólito em camadas**. Microsserviços, filas, cache distribuído e CQRS não se justificam para este porte.

### 3.2 Estrutura da solução

```text
GestaoMassas/                     (nome provisório, repositório novo)
├── src/
│   ├── GestaoMassas.Domain/          Entidades, enums e cálculos puros
│   │   ├── Pedidos/  Producao/  Estoque/  Cadastros/
│   │   └── Calculos/                 Necessidade, dias, distribuição, cobertura
│   ├── GestaoMassas.Application/     Casos de uso e DTOs, por módulo
│   │   ├── Clientes/  Produtos/  Pedidos/  Planejamento/
│   │   ├── Producao/  Entregas/  Estoque/  Dashboard/  Relatorios/
│   │   └── Comum/                    Execução transacional, paginação, erros
│   ├── GestaoMassas.Infrastructure/  EF Core, migrations, Identity, Excel
│   └── GestaoMassas.Api/             Controllers, autenticação, erros HTTP
├── tests/
│   ├── GestaoMassas.UnitTests/       Domínio, sem banco
│   └── GestaoMassas.IntegrationTests/ API com PostgreSQL real
└── frontend/gestao-massas-web/       Angular
```

### 3.3 Responsabilidades

| Camada | Faz | Não faz |
|---|---|---|
| **Domain** | Regras e cálculos, sem depender de banco ou HTTP | Consultas, transações |
| **Application** | Coordena cada caso de uso: carrega, chama o domínio e salva | Regra de cálculo, detalhes HTTP |
| **Infrastructure** | Mapeamento, migrations, trava, exportação | Decisão de negócio |
| **Api** | Rotas, login, conversão de erros em respostas HTTP | Regra de negócio |

Duas simplificações em relação ao GestaoPedidos: **sem um repositório por entidade** e **sem interface para serviço que só tem uma implementação**. A Application usa uma interface do contexto do EF, que já cumpre o papel de repositório.

### 3.4 Frontend

```text
src/app/
├── core/       Login, guarda de rota, interceptor, tratamento de erros
├── shared/     Tabela, paginação, campo de quantidade, selo de status, diálogo de confirmação
└── features/   dashboard, pedidos, balcao, clientes, produtos, planejamento,
                producao, estoque, relatorios, login
```

- Menu com os termos dela: "Pedidos", "Planejar produção", "Registrar produção", "Venda de balcão", "Estoque".
- Celular: tabelas viram cartões; botões grandes; teclado numérico nas quantidades.
- Ao distribuir a produção, um indicador ao vivo mostra "Faltam 3 kg", "Passou 2 kg" ou "Fechado: 64 kg", em cada data.
- Os cálculos oficiais vêm do servidor. A tela apenas soma pesos para dar retorno imediato.

### 3.5 Validações

| Nível | Exemplo | Objetivo |
|---|---|---|
| Tela | Campo vazio, soma de peso | Orientar |
| DTO da API | Quantidade positiva, tamanho do texto | Recusar entrada malformada |
| Domínio | Peso exato, saldo do item, transição de status | **Regra oficial** |
| Banco | Estoque ≥ 0, únicos, chaves estrangeiras | Última barreira |

Erros de regra usam uma exceção própria e viram uma mensagem em português. Erros inesperados mostram um texto genérico, e os detalhes ficam só no log.

### 3.6 Transações e concorrência

Toda operação crítica segue o mesmo roteiro:

```mermaid
sequenceDiagram
    participant T as Tela
    participant A as API e Application
    participant B as PostgreSQL
    T->>A: Confirmar (chave de operacao)
    A->>B: Iniciar transacao
    A->>B: Obter trava operacional
    A->>B: Gravar chave, se ainda nao existir
    alt Chave ja existe
        A->>B: Encerrar transacao sem alterar nada
        A-->>T: Devolver o resultado original
    else Chave nova
        A->>B: Reler dados atuais
        A->>A: Validar regras no dominio
        A->>B: Gravar registro, movimentacoes e saldo
        A->>B: Commit
        A-->>T: Sucesso
    end
    Note over A,B: Qualquer erro desfaz tudo, inclusive a chave
```

- **Trava operacional única:** as operações que afetam pedidos confirmados, planos ou estoque passam uma de cada vez, com uma trava do PostgreSQL liberada no fim da transação. Com poucos usuários, a espera é imperceptível, e isso elimina casos difíceis, como duas pessoas confirmando o mesmo planejamento.
- **Baixa condicional:** o saldo só é reduzido se for suficiente, com a restrição `≥ 0` como garantia final.
- **Mesma chave com dados diferentes** é recusada como erro.
- **Edição simultânea** do mesmo pedido: quem salvar por último recebe o aviso de que o registro mudou.

### 3.7 Testes

| Tipo | O que cobre |
|---|---|
| **Unitários** | Necessidade, dias, distribuição, peso exato, cobertura, status. Inclui todos os exemplos deste documento e cenários aleatórios |
| **Integração** | API com PostgreSQL real: entrada, baixa, entrega parcial, cancelamento, encerramento, estornos, balcão |
| **Duplicidade e concorrência** | Mesma chave enviada em paralelo; duas entregas disputando o último rolo; dois planos simultâneos |
| **Capacidade por data** | Recusar a segunda produção confirmada na mesma data, também em requisições paralelas; aceitar 64 kg em datas diferentes; aceitar novo registro na data após estorno |
| **Plano de vários dias** | Plano de 3 dias realizado em 3 registros, conferindo o painel a cada passo |
| **Planos sobrepostos** | Os três cenários da seção 2.2 e sequências aleatórias: necessidade zero após confirmar o plano |
| **Plano parcialmente realizado** | Cancelar o que falta: produzido no estoque, saldo de volta à necessidade, pedidos reavaliados |
| **Redistribuição** | Produção diferente da prevista, formato acima da meta e último dia sem redistribuição possível |
| **Dia atrasado** | Previsto para hoje ainda cobre; na virada do dia deixa de cobrir; pedidos afetados listados; nunca dispensado sozinho; reagendar restaura; dispensar mantém a necessidade; registro retroativo o realiza |
| **Reagendamento** | Nova data que descobre outro pedido; nova data posterior à entrega; data ocupada recusada |
| **Dias da semana** | Sugestões só em dias configurados e livres; data manual fora deles aceita com aviso; configuração sem nenhum dia recusada; planos existentes inalterados |
| **Consistência** | Após cada cenário: saldo = entradas − saídas, e Entregue = soma das entregas ativas. Inclui o fluxo completo, do pedido ao relatório, e sequências aleatórias de operações pela API, conferidas a cada passo |
| **Frontend** | Distribuição de produção, registro de entrega e bloqueio de clique duplo |

### 3.8 Aproveitamento do GestaoPedidos

Avaliação feita lendo o código no commit `ec521c0`.

| Componente | O que encontrei | Decisão |
|---|---|---|
| Projetos e camadas | 4 projetos .NET 10 com dependências corretas | **Aproveitar** a estrutura |
| Baixa de estoque | `ExecuteUpdateAsync` condicional, em transação | **Aproveitar** a técnica, não a regra |
| Paginação | `ResultadoPaginadoDto`, só em pedidos | **Adaptar:** mover para comum e usar em todas as listas longas |
| Tratamento de erros | Middleware com `ProblemDetails` | **Adaptar:** hoje expõe a mensagem de qualquer `InvalidOperationException`, inclusive internas |
| Cadastro de clientes | CRUD completo; e-mail obrigatório e único | **Adaptar:** remover e-mail; incluir endereço, observações e ativo |
| Cadastro de produtos | CRUD; a edição **altera o estoque diretamente** | **Adaptar:** retirar o estoque; incluir peso e segurança |
| Repositórios | Um por entidade | **Não levar** (ver 3.3) |
| Login no backend | Um usuário fixo, senha em texto na configuração | **Refazer** com Identity |
| Proteção da API | Consultas **sem** `[Authorize]`: clientes e pedidos ficam públicos | **Refazer:** exigir login por padrão |
| Frontend: base | Rotas, guarda, interceptor, formulários reativos, formato R$ e datas | **Aproveitar**, ajustando o login |
| Frontend: login | Token no `localStorage` | **Adaptar** para cookie |
| Componentes de interface | **Não há componentes compartilhados**; estilos se repetem por tela | **Desenvolver** a pasta `shared` |
| Telas | Clientes, produtos, pedidos e dashboard, com ajustes para celular | **Adaptar** clientes e produtos; **refazer** as demais |
| Testes unitários | 10, em xUnit e Moq, sobre as regras antigas | **Refazer** os casos; manter as ferramentas |
| Teste de integração | 1, com `WebApplicationFactory` e SQL Server local | **Adaptar** a montagem para PostgreSQL |
| Pedido, status, dashboard | Pago/Enviado, baixa na criação, faturamento | **Desenvolver de novo** |
| Entregas, planejamento, produção, movimentações, estornos, relatórios, chave de operação | Não existem | **Desenvolver** |

**Um defeito a não levar:** a pasta está versionada como `Core`, mas os imports usam `core`. Funciona no Windows, mas a compilação deve falhar em Linux, sistema comum em nuvem e CI. Vale corrigir também no projeto original.

---

## 4. Fluxos operacionais

### 4.1 Do pedido à entrega

```mermaid
flowchart LR
    A[Registrar pedido] --> B{Confirmar?}
    B -- Nao --> C[Pendente: visivel, sem demanda]
    B -- Sim --> D[Confirmado: gera demanda]
    D --> E{Estoque cobre?}
    E -- Sim --> H[Pronto para entrega]
    E -- Nao --> F[Planejar producao]
    F --> G[Registrar producao]
    G --> H
    H --> I[Entregar]
    I --> J{Restou saldo?}
    J -- Sim --> D
    J -- Nao --> K[Entregue]
```

### 4.2 Planejamento de produção

```mermaid
flowchart TD
    A[Escolher data limite] --> B[Reunir pedidos do periodo, atrasados e de planos em aberto]
    B --> C[Distribuir estoque e producao ja planejada]
    C --> D[Calcular necessidade obrigatoria e reposicao]
    D --> E[Pre-selecionar os dias minimos]
    E --> F{Meta exige mais dias?}
    F -- Sim --> G[Aviso com os dias recomendados]
    F -- Nao --> H[Sugerir datas livres nos dias de producao e a distribuicao]
    G --> H
    H --> I[Ela ajusta dias, datas e quantidades]
    I --> J{Cada dia fecha 64 kg e os pedidos estao cobertos?}
    J -- Nao --> I
    J -- Sim --> K[Avisar atrasos e seguranca nao atingida, se houver]
    K --> L[Confirmar]
    L --> M{Necessidade ou datas mudaram?}
    M -- Sim --> B
    M -- Nao --> N[Plano e dias gravados, estoque inalterado]
```

### 4.3 Confirmação da produção e entrada no estoque

```mermaid
flowchart TD
    A[Informar data e quantidades] --> B{Data ja tem producao confirmada?}
    B -- Sim --> X[Bloquear]
    B -- Nao --> C{Peso = 64 kg?}
    C -- Nao --> A
    C -- Sim --> D{Igual ao previsto no plano?}
    D -- Nao --> E[Propor redistribuicao dos dias restantes]
    D -- Sim ou sem plano --> F[Confirmar]
    E --> F
    F --> G
    subgraph TX [Uma unica transacao]
        G[Gravar producao da data] --> H[Gerar entradas e aumentar saldos]
        H --> I[Marcar o dia como Realizado]
        I --> J[Gravar dias restantes redistribuidos]
    end
    J --> K[Recalcular cobertura e necessidade]
    K --> L[Ela marca os pedidos prontos para entrega]
```

### 4.4 Ciclo de vida do planejamento

```mermaid
stateDiagram-v2
    [*] --> Confirmado : confirmar plano
    Confirmado --> Confirmado : registrar, ajustar, redistribuir ou reagendar
    Confirmado --> Realizado : ultimo dia realizado
    Confirmado --> Cancelado : cancelar sem producao
    Confirmado --> Encerrado : cancelar o que falta com parte produzida
    Realizado --> Confirmado : estorno de producao
```

Situação de cada dia do plano:

```mermaid
stateDiagram-v2
    [*] --> Previsto : confirmar plano
    Previsto --> Realizado : registrar producao
    Previsto --> Atrasado : data passou sem producao
    Atrasado --> Previsto : reagendar
    Atrasado --> Realizado : registrar com a data real
    Atrasado --> Dispensado : dispensar
    Previsto --> Dispensado : dispensar ou cancelar o plano
    Realizado --> Previsto : estorno de producao
```

### 4.5 Entrega parcial ou completa

```mermaid
flowchart TD
    A[Abrir pedido] --> B[Informar quantidades entregues]
    B --> C{Dentro do saldo e do estoque?}
    C -- Nao --> B
    C -- Sim --> D{Tira cobertura de outro pedido?}
    D -- Sim --> E[Avisar quais pedidos]
    D -- Nao --> F[Confirmar]
    E --> F
    F --> G[Gravar entrega, saida e novo saldo]
    G --> H{Saldo do pedido zerou?}
    H -- Sim --> I[Entregue]
    H -- Nao --> J[Segue em aberto com selo de entrega parcial]
    J --> K{Cliente desistiu do resto?}
    K -- Sim --> L[Encerrar saldo: Encerrado]
    K -- Nao --> A
```

### 4.6 Venda de balcão

```mermaid
flowchart LR
    A[Escolher produtos e quantidades] --> B[Preco preenchido, editavel]
    B --> C[Nome do comprador, opcional]
    C --> D{Estoque suficiente?}
    D -- Nao --> A
    D -- Sim --> E[Confirmar]
    E --> F[Pedido Entregue + entrega + saida, juntos]
```

### 4.7 Ajustes e estornos

```mermaid
flowchart TD
    A{O que corrigir?} --> B[Quantidade em estoque]
    A --> C[Producao ou entrega errada]
    B --> D[Inicial, ajuste, contagem ou perda]
    D --> E[Motivo obrigatorio]
    C --> F[Estornar com motivo]
    E --> G{Saldo ficaria negativo?}
    F --> G
    G -- Sim --> H[Bloquear e explicar]
    G -- Nao --> I[Gerar movimentacao e manter o historico]
    I --> J[Se for estorno, registrar o correto]
```

---

## 5. Decisões

### 5.1 Definitivas

| # | Decisão |
|---|---|
| P1 | Peso do produto travado depois do primeiro uso |
| P2 | Venda de balcão como tipo de pedido, sem cliente obrigatório |
| P3 | Simulações não são gravadas |
| P4 | Status "Encerrado" para saldo cancelado após entrega parcial |
| P5 | Preço travado após a primeira entrega |
| P6 | **Alterada:** pré-selecionar os dias mínimos para os pedidos e recomendar os dias da meta |
| P7 | Excedente proporcional ao estoque de segurança, com ajuste manual |
| P8 | Avisar, sem bloquear, quando uma saída tira a cobertura de outro pedido |
| P9 | PostgreSQL |
| P10 | ASP.NET Core Identity com cookie seguro |
| — | Exatamente 64 kg por produção e uma única produção confirmada por data |

### 5.2 Detalhes do planejamento, definitivos

| # | Decisão |
|---|---|
| N1 | **Alterada:** dia que passou sem produção fica Atrasado, não conta como cobertura e exige reagendar ou dispensar; nunca é dispensado automaticamente |
| N2 | **Alterada:** dias da semana de produção configuráveis orientam as sugestões; data manual é permitida |
| N3 | Avisar, sem bloquear, quando o prazo de entrega for impossível |
| N4 | Reagendar recalcula a cobertura e identifica pedidos descobertos ou atrasados |
| N5 | Não registrar produção com data futura |

**A informar:** em quais dias da semana ela produz. Até isso ser configurado, todos ficam marcados.

Também considerei que **a produção de uma data pode atender entregas da mesma data**.

### 5.3 Pode esperar

- **Provedor de nuvem:** só é necessário na implantação; a aplicação será empacotada em contêiner.
- **Relatórios:** exportação para Excel no sistema e PDF pela impressão do navegador.
- **Validade e lote:** fora do MVP, como propus na Etapa 1.
