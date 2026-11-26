# MeuDiarioSenac

Aplicação full-stack para gerenciamento de um diário pessoal, com autenticação de usuários e CRUD completo de registros. O back-end é construído em C#/.NET com arquitetura em camadas, persistência via Entity Framework Core (MySQL) e exposto tanto por uma aplicação de console quanto por uma Web API. O front-end é construído em Angular e consome a Web API.

> O front-end era mantido no repositório [DiarioFront](https://github.com/Butzki/DiarioFront) e foi incorporado na pasta `frontend/` deste repositório, com o histórico de commits preservado (`git subtree`).

## Tecnologias

| Tecnologia | Uso neste projeto |
|---|---|
| **.NET 9 / C#** | Linguagem e runtime |
| **ASP.NET Core Minimal APIs** | Endpoints HTTP (`Diario.WebApi`) |
| **Entity Framework Core 9 (Pomelo.MySql)** | ORM e migrations contra MySQL, com retry automático de conexão |
| **MySQL** | Banco de dados relacional |
| **System.IdentityModel.Tokens.Jwt** | Geração e validação de token JWT, com claims do usuário autenticado |
| **.NET User Secrets** | Armazenamento local de credenciais sensíveis, fora do controle de versão |
| **ASP.NET Core Identity (`PasswordHasher`)** | Hash das senhas de usuário (PBKDF2 com salt) |
| **ASP.NET Core Rate Limiting** | Limite de requisições por IP nos endpoints de usuário (token bucket) |
| **Angular 18** (standalone components) | Framework do front-end — sem `NgModule`, cada componente declara seus próprios imports |
| **Angular SSR (`@angular/ssr`)** | Renderização no servidor configurada (`server.ts`, `app.config.server.ts`) |
| **RxJS** | Observables para as chamadas HTTP (`HttpClient`), incluindo retry com backoff |
| **TypeScript** | Linguagem do front-end |
| **Karma + Jasmine** | Testes unitários do front-end (scaffolding pronto, specs ainda vazios) |

## Estrutura do projeto

Arquitetura em camadas, cada uma só referenciando a camada imediatamente abaixo — sem dependências circulares:

```
Diario            (Console)   ─┬─→ Diario.Business ─┬─→ Diario.Model
Diario.WebApi      (API)      ─┤                    │
                                ├─→ Diario.Data ──────┘
                                └─→ Diario.Service ──┬─→ Diario.Business
                                                       ├─→ Diario.Data
                                                       └─→ Diario.Model

frontend           (Angular)  ──HTTP──→ Diario.WebApi
```

- **`Diario.Model`** — entidades de domínio puras (`Registro`, `Usuario`), sem lógica nem dependência de banco.
- **`Diario.Data`** — acesso a dados: `MeuDiarioSENACContext` (o `DbContext` do EF Core) e os DAOs (`RegistroDAO`, `UsuarioDAO`).
- **`Diario.Business`** — regras de validação de negócio (`RegistroBusiness`, `UsuarioBusiness`), cada regra lança `ArgumentException` com mensagem explicando o motivo.
- **`Diario.Service`** — orquestra Business + Data numa única operação (ex: validar, atribuir metadados e depois persistir). É a camada que tanto o Console quanto a WebApi consomem, evitando duplicar lógica entre as duas interfaces. Também contém o `TokenService`, responsável por gerar o JWT com as claims do usuário, e o hash de senha no `UsuarioService`.
- **`Diario`** — aplicação de console com menu interativo, consome `Diario.Service` diretamente.
- **`Diario.WebApi`** — expõe os mesmos recursos via HTTP (Minimal APIs), também consumindo `Diario.Service`, com autenticação JWT obrigatória no grupo `/registros`. Os contratos de entrada e saída ficam em `Dtos.cs`.
- **`frontend`** — aplicação Angular:

```
frontend/src/app/
├── app.component.ts              — componente raiz, renderiza <router-outlet>
├── app.routes.ts                 — rotas: /login e / (protegida por guard)
├── app.config.ts                 — providers globais (router, HttpClient com interceptor, hidratação SSR)
├── services/
│   ├── autenticacao.service.ts       — login, cadastro e armazenamento do token
│   ├── autenticacao.interceptor.ts   — adiciona o header Authorization em toda requisição
│   └── autenticacao.guard.ts         — impede acessar / sem token
└── components/
    ├── login/                    — tela de login e cadastro
    └── registros/
        ├── registros.component.ts    — lista registros, modal de criação, chama a API
        └── card-registro/
            ├── Registro.ts           — interface do modelo de dados do front
            └── card-registro.component.ts — exibe um registro individual
```

## Funcionalidades atuais

- CRUD completo de registros (inserir, listar, buscar por ID, atualizar, remover), sempre restrito ao usuário autenticado
- Cadastro e autenticação de usuários (`POST /usuarios/registrar`, `POST /usuarios/login`)
- **Senhas armazenadas com hash** (`PasswordHasher` do ASP.NET Core Identity) — o banco nunca guarda a senha em texto puro, e a verificação no login compara o hash
- Geração de token JWT com claims (`ClaimTypes.NameIdentifier`, `ClaimTypes.Name`) — o `usuarioId` usado em todas as operações de registro vem do token validado, **nunca** de um parâmetro de URL ou do corpo da requisição, evitando acesso indevido a dados de outro usuário (IDOR)
- **Data do registro atribuída automaticamente pelo servidor** (`DateTime.Now`, no momento da criação e da edição), não pelo cliente — elimina problemas de fuso horário/relógio divergente e a necessidade de o cliente calcular ou validar a data
- **DTOs** para entrada e saída da API — o cliente só consegue enviar `titulo`/`conteudo` (registros) e `nome`/`senha` (usuários); `id`, `data` e `usuarioId` enviados no corpo são descartados (proteção contra over-posting)
- Validações de regra de negócio antes de qualquer persistência (título obrigatório/máx. 50 caracteres, conteúdo máx. 3000 caracteres; nome de usuário obrigatório/máx. 50 caracteres, senha mínima de 6 caracteres)
- Middleware global de tratamento de exceções: `ArgumentException` (erro de validação de negócio) vira `400` com a mensagem explicando o motivo; qualquer outra exceção não tratada vira `500` genérico, sem detalhes internos expostos
- **Rate limiting** nos endpoints `/usuarios`: cada IP tem 5 tentativas e recupera 1 a cada 10 segundos; acima disso a API responde `429 Too Many Requests` (dificulta ataques de força bruta em senhas)
- **Retry com backoff** em falhas temporárias: o EF Core repete a operação quando a conexão com o MySQL falha momentaneamente (`EnableRetryOnFailure`), e o front repete a listagem de registros até 3 vezes (1s, 2s, 4s) quando o servidor está fora do ar ou responde `5xx`
- Front-end:
  - Tela de login e cadastro integrada aos endpoints de usuário, com mensagens de erro vindas da API
  - Token JWT salvo no `localStorage` e enviado automaticamente em toda requisição por um interceptor HTTP
  - Rota de registros protegida por guard; token expirado ou inválido (`401`) leva de volta ao login
  - Listagem de registros ao carregar a página e criação de novo registro via modal (título + conteúdo)
  - Botão de sair (avatar no cabeçalho)

## Endpoints da WebApi

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `POST` | `/usuarios/registrar` | Não (com rate limit) | Cria um novo usuário |
| `POST` | `/usuarios/login` | Não (com rate limit) | Autentica um usuário e retorna o token JWT |
| `GET` | `/registros` | Sim (Bearer) | Lista os registros do usuário autenticado |
| `GET` | `/registros/{id}` | Sim (Bearer) | Busca um registro por ID (só retorna se pertencer ao usuário autenticado) |
| `POST` | `/registros` | Sim (Bearer) | Cria um novo registro para o usuário autenticado e retorna `201` com o registro criado |
| `PUT` | `/registros/{id}` | Sim (Bearer) | Atualiza um registro existente do usuário autenticado |
| `DELETE` | `/registros/{id}` | Sim (Bearer) | Remove um registro do usuário autenticado |

Para os endpoints autenticados, envie o header:
```
Authorization: Bearer <token recebido no login>
```

## Contratos de requisição/resposta (DTOs)

Os endpoints recebem e devolvem DTOs (`Diario.WebApi/Dtos.cs`), não o model de domínio. **Estes são os únicos campos aceitos** — qualquer outro campo enviado (`id`, `data`, `usuarioId`) é descartado pelo servidor.

**`POST /usuarios/registrar`** e **`POST /usuarios/login`** (`UsuarioDto`)
```json
{
  "nome": "string",
  "senha": "string"
}
```

**`POST /registros`** e **`PUT /registros/{id}`** (`RegistroDto`)
```json
{
  "titulo": "string",
  "conteudo": "string"
}
```
> Não envie `data`: ela é sempre atribuída pelo servidor no momento da criação e da edição (`DateTime.Now`).

**Resposta de um registro** (`GET`, `POST`) (`RegistroResponseDto`)
```json
{
  "id": 11,
  "titulo": "string",
  "data": "2026-10-21T21:14:09.366279",
  "conteudo": "string"
}
```
> O `usuario` e o `usuarioId` não são retornados. Além disso, a propriedade de navegação `Usuario` do model `Registro` é marcada com `[JsonIgnore]`, como segunda camada de proteção para nunca expor dados do usuário.

**Resposta de erro** (`400`)
```json
{
  "erro": "O título não pode estar vazio ou nulo."
}
```

## Como rodar

### Pré-requisitos

- .NET SDK 9 instalado
- MySQL Server rodando localmente
- Ferramenta `dotnet-ef` instalada globalmente:
  ```bash
  dotnet tool install --global dotnet-ef
  ```
- Node.js e npm instalados (para o front-end)

### Passo a passo

```bash
git clone https://github.com/Butzki/MeuDiarioSenac.git
cd MeuDiarioSenac
dotnet restore
```

### Configuração do ambiente (obrigatória, uma vez por máquina)

As credenciais sensíveis (connection string do MySQL e chave de assinatura do JWT) **não estão no código** — ficam fora do repositório via [.NET User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), para nunca serem commitadas por engano. Cada pessoa que for rodar o projeto, em qualquer máquina, precisa configurar isso localmente antes do primeiro `dotnet run`:

```bash
cd Diario.Data
dotnet user-secrets set "ConnectionStrings:Default" "server=localhost;database=MeuDiarioSenac;uid=root;pwd=SUA_SENHA_LOCAL"

cd ../Diario.WebApi
dotnet user-secrets set "JWTSettings:SecretKey" "$(openssl rand -base64 48)"
cd ..
```

> O `UserSecretsId` de cada projeto já vem commitado no `.csproj` — só o `set` acima é necessário. Se você pular esse passo, a aplicação lança um erro claro avisando qual configuração está faltando, em vez de falhar silenciosamente.

| Chave | Projeto | Em produção (variável de ambiente) |
|---|---|---|
| `ConnectionStrings:Default` | `Diario.Data` | `ConnectionStrings__Default` |
| `JWTSettings:SecretKey` | `Diario.WebApi` | `JWTSettings__SecretKey` |

> User Secrets é só para desenvolvimento. Em um servidor (Linux, Docker, nuvem), defina as mesmas chaves como variáveis de ambiente, usando duplo underscore (`__`) no lugar dos dois-pontos. Nenhuma mudança de código é necessária.

Depois de configurado, aplique as migrations:

```bash
cd Diario.Data
dotnet ef database update
cd ..
```

Para rodar a **WebApi**:
```bash
dotnet run --project Diario.WebApi
```

Para rodar o **Console**:
```bash
dotnet run --project Diario
```

Para rodar o **front-end** (com a WebApi já rodando em `http://localhost:5109`):
```bash
cd frontend
npm install
npm start
```

Acesse `http://localhost:4200`, crie uma conta preenchendo usuário e senha e clicando em "Cadastre-se", e depois clique em "Entrar".

O front chama a API pelo prefixo `/api`, que o **proxy de desenvolvimento** (`frontend/src/proxy.conf.json`, ligado ao `ng serve` via `angular.json`) redireciona para `http://localhost:5109`. Isso evita problema de CORS em desenvolvimento, sem precisar configurar nada no back.

## Boas práticas já aplicadas neste projeto (referência rápida)

Para quem está começando em C#/.NET e Angular, estes são os padrões que este repositório já segue e vale manter em qualquer projeto novo:

- **Nomenclatura PascalCase** para projetos, pastas e classes (`Diario.Business`, não `diario.business`) — é a convenção oficial do .NET.
- **Uma responsabilidade por camada**: o Model nunca sabe de banco; o Data nunca valida regra de negócio; o Business nunca persiste nada.
- **Validação lança exceção com mensagem clara**, em vez de retornar `bool`/`null` silenciosamente — quem chama sempre sabe exatamente o que deu errado.
- **Middleware central de tratamento de exceções**, em vez de `try/catch` espalhado em cada endpoint — um único lugar decide o status code e o formato do erro.
- **Dados derivados do servidor não confiam no cliente**: a data do registro e o `usuarioId` das operações são sempre atribuídos a partir do servidor/token, nunca do corpo da requisição ou da URL.
- **DTOs separados do model de domínio**: a API define exatamente o que entra e o que sai, sem expor nem aceitar campos internos.
- **Senha nunca em texto puro**: só o hash é persistido, usando uma implementação pronta e auditada em vez de criptografia feita à mão.
- **Credenciais sensíveis fora do código** (User Secrets local, nunca commitadas) — cada máquina configura as suas.
- **Retry só em operações seguras de repetir**: o front repete apenas a listagem (`GET`), nunca a criação (`POST`), para não duplicar registros.
- **Migrations como histórico versionado do banco**, nunca alterar uma tabela manualmente fora desse fluxo.
- **Nenhuma biblioteca adicionada sem necessidade concreta** — o projeto evolui com o mínimo de dependências que resolve o problema atual (os pacotes adicionados para User Secrets e hash de senha são oficiais da Microsoft).
- **Standalone components com `imports` explícito** — cada componente declara exatamente do que depende, sem módulo compartilhado escondendo a dependência real.
- **Um componente, uma pasta, com seu próprio `.ts`/`.html`/`.css`/`.spec.ts`** — fácil de localizar e isolar.
- **Interface TypeScript para o modelo de dados** (`Registro.ts`) em vez de usar objetos soltos (`any`) — o editor avisa em tempo de escrita se um campo estiver errado.
- **Proxy de desenvolvimento** em vez de hardcodar a URL completa da API no componente — facilita trocar de ambiente (dev/produção) sem mudar código.
- **Interceptor e guard** centralizam a autenticação do front: nenhum componente precisa lembrar de enviar o token ou checar se o usuário está logado.

## Pendências conhecidas

Resumo rápido do que ainda falta:

- A senha do MySQL e a chave JWT usadas antes da migração para User Secrets continuam visíveis no histórico do Git — devem ser trocadas por valores novos em qualquer ambiente que ainda as use
- Contas criadas antes do hash de senha precisam ser recriadas (o login compara hash, não texto puro)
- Front-end ainda não permite editar nem remover registros (os endpoints `PUT`/`DELETE` já existem no back)
- Specs do front-end ainda vazios e nenhum teste automatizado no back-end
- Sem documentação interativa da API (OpenAPI), sem pipeline de CI e sem `docker-compose` para subir banco + API com um comando
- O `DbContext` é criado com `new` dentro de cada DAO, em vez de injeção de dependência
