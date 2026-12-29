# GestaoMassas

Gestão de produção e venda de massa de pastel. A modelagem, as regras e a arquitetura aprovadas estão em
[docs/etapas-2-e-3-modelagem-e-arquitetura.md](docs/etapas-2-e-3-modelagem-e-arquitetura.md).

**Situação:** login, clientes, produtos, pedidos (criar, consultar, editar, confirmar e cancelar), estoque (saldo, estoque inicial, contagem, ajustes, perdas e histórico) e planejamento da produção (simular, confirmar, ajustar, reagendar, dispensar e cancelar; situação dos pedidos; dias da semana e kg por dia), registro de produção (entrada no estoque, redistribuição dos dias restantes, estorno e pedidos prontos para entrega), entregas (baixa do estoque, entrega parcial, encerramento do saldo, venda de balcão e estorno) início com o resumo do dia (pedidos, necessidade de produção, estoque, próximas entregas e produções recentes) e relatórios (pedidos, produção, movimentações e estoque atual, com Excel e impressão em PDF). O MVP aprovado está completo.

## Estrutura

| Pasta | Conteúdo |
|---|---|
| `src/GestaoMassas.Domain` | Regras e cálculos, sem dependência de banco ou HTTP |
| `src/GestaoMassas.Application` | Casos de uso, por módulo |
| `src/GestaoMassas.Infrastructure` | EF Core, migrations, usuários, planilhas Excel |
| `src/GestaoMassas.Api` | API REST, login e entrega do Angular compilado |
| `frontend/gestao-massas-web` | Angular 21 |
| `tests` | Testes unitários e de integração |
| `docker-compose.yml` | PostgreSQL 17 de desenvolvimento |

## Requisitos

- .NET SDK 10
- Node.js 22
- Docker Desktop, somente para o PostgreSQL de desenvolvimento (os testes não precisam)

No Windows, use uma pasta de caminho curto, como `C:\Projetos\GestaoMassas`: o .NET não compila quando os
caminhos passam de 260 caracteres.

## Banco de dados (Docker)

O Docker Compose executa apenas o PostgreSQL 17. A API e o Angular rodam localmente.

Na primeira vez, crie o arquivo `.env` e troque a senha dentro dele:

```powershell
Copy-Item .env.example .env
```

| Variável | Uso |
|---|---|
| `POSTGRES_USER` | Usuário do banco |
| `POSTGRES_PASSWORD` | Senha do banco |
| `POSTGRES_DB` | Nome do banco |
| `POSTGRES_PORT` | Porta neste computador (padrão: 5432) |

Comandos, sempre na raiz do projeto e com o Docker Desktop aberto:

| Ação | Comando |
|---|---|
| Iniciar e aguardar ficar pronto | `docker compose up -d --wait` |
| Verificar (deve mostrar `healthy`) | `docker compose ps` |
| Ver mensagens do banco | `docker compose logs postgres` |
| Reiniciar | `docker compose restart postgres` |
| Parar | `docker compose stop` |
| Parar e remover o contêiner, **mantendo os dados** | `docker compose down` |
| **Apagar todos os dados** | `docker compose down -v` |

Os dados ficam no volume `gestao-massas_dados_postgres`. Só o último comando os apaga, sem recuperação.

Usuário, senha e nome do banco valem apenas na **criação do volume**. Mudar o `.env` depois não altera um
banco existente. Já a porta pode ser trocada a qualquer momento, com novo `docker compose up -d --wait`.

## Primeira configuração

Na raiz do projeto, use os mesmos valores do `.env` e troque o que está entre `<>`:

```powershell
dotnet user-secrets set "ConnectionStrings:Padrao" "Host=127.0.0.1;Port=5432;Database=gestao_massas;Username=gestao_massas;Password=<senha do .env>" --project src/GestaoMassas.Api
dotnet user-secrets set "UsuarioInicial:Login" "<login>" --project src/GestaoMassas.Api
dotnet user-secrets set "UsuarioInicial:Nome" "<nome>" --project src/GestaoMassas.Api
dotnet user-secrets set "UsuarioInicial:Senha" "<senha com 10 ou mais caracteres>" --project src/GestaoMassas.Api
```

Mantenha `127.0.0.1` em vez de `localhost`: no Windows, `localhost` tenta antes um endereço em que o banco não
atende, e cada conexão nova demora cerca de 2 segundos.

A API **não** lê o `.env`. Se mudar a porta nele, atualize também a connection string.

Em desenvolvimento, as tabelas são criadas ao iniciar a API. O usuário inicial só é criado quando
ainda não existe nenhum.

## Executar

Com o banco iniciado, em dois terminais:

```powershell
dotnet run --project src/GestaoMassas.Api
```

```powershell
cd frontend/gestao-massas-web
npm ci
npm start
```

Acesse http://localhost:4200.

Para usar um único endereço, como em produção, execute `npm run build` e acesse a API em
http://localhost:5080. O Angular é compilado para `src/GestaoMassas.Api/wwwroot`.

## Testes

```powershell
dotnet test GestaoMassas.slnx
```

Não precisam do Docker. Os testes de integração usam um PostgreSQL real e temporário, baixado na primeira execução pelo pacote
MysticMind.PostgresEmbed. Não executam em terminal de administrador, por restrição do PostgreSQL.

```powershell
cd frontend/gestao-massas-web
npm test -- --watch=false
```

## Migrations

```powershell
dotnet ef migrations add <Nome> -p src/GestaoMassas.Infrastructure -s src/GestaoMassas.Api -o Persistencia/Migrations
```

Fora de desenvolvimento, as migrations só são aplicadas ao iniciar se `Banco__AplicarMigrations=true`.

## Segurança

- Sessão em cookie `HttpOnly` e `SameSite=Strict`, sempre `Secure` fora de desenvolvimento.
- Toda rota da API exige login, exceto as marcadas como anônimas; um teste confere essa lista.
- Cinco senhas erradas bloqueiam o usuário por 15 minutos.
- Atrás de um proxy HTTPS, defina `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.
