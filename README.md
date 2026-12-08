# MeuDiarioSenac

Aplicação full-stack de diário pessoal, com cadastro e login de usuários e CRUD de registros. O back-end é feito em C#/.NET, dividido em camadas, com Entity Framework Core e MySQL, e pode ser usado por uma aplicação de console ou por uma Web API. O front-end é feito em Angular e consome a Web API.

## Tecnologias

| Tecnologia | Uso neste projeto |
|---|---|
| **.NET 9 / C#** | Linguagem e runtime |
| **ASP.NET Core Minimal APIs** | Endpoints HTTP (`Diario.WebApi`) |
| **Entity Framework Core 9 (Pomelo.MySql)** | ORM e migrations no MySQL, com nova tentativa automática de conexão |
| **MySQL** | Banco de dados relacional |
| **System.IdentityModel.Tokens.Jwt** | Geração e validação do token JWT com os dados do usuário logado |
| **.NET User Secrets** | Guarda as credenciais localmente, fora do repositório |
| **ASP.NET Core Identity (`PasswordHasher`)** | Hash das senhas (PBKDF2 com salt) |
| **ASP.NET Core Rate Limiting** | Limite de requisições por IP nos endpoints de usuário (token bucket) |
| **Angular 18** (standalone components) | Framework do front-end, sem `NgModule` (cada componente declara seus imports) |
| **Angular SSR (`@angular/ssr`)** | Renderização no servidor configurada (`server.ts`, `app.config.server.ts`) |
| **RxJS** | Observables das chamadas HTTP (`HttpClient`), incluindo retry com backoff |
| **TypeScript** | Linguagem do front-end |
| **Karma + Jasmine** | Testes unitários do front-end (estrutura criada, specs ainda vazios) |

## Estrutura do projeto

O projeto é dividido em camadas. Cada camada só referencia as camadas abaixo dela, então não há dependência circular:

```
Diario            (Console)   ─┬─→ Diario.Business ─┬─→ Diario.Model
Diario.WebApi      (API)      ─┤                    │
                                ├─→ Diario.Data ──────┘
                                └─→ Diario.Service ──┬─→ Diario.Business
                                                       ├─→ Diario.Data
                                                       └─→ Diario.Model

frontend           (Angular)  ──HTTP──→ Diario.WebApi
```

- **`Diario.Model`**: entidades (`Registro`, `Usuario`), sem lógica e sem acesso ao banco.
- **`Diario.Data`**: acesso ao banco, com o `MeuDiarioSENACContext` (`DbContext` do EF Core) e os DAOs (`RegistroDAO`, `UsuarioDAO`).
- **`Diario.Business`**: regras de validação (`RegistroBusiness`, `UsuarioBusiness`). Quando uma regra falha, é lançada uma `ArgumentException` com a mensagem do erro.
- **`Diario.Service`**: junta Business e Data em uma operação só (validar, preencher os dados automáticos e salvar). O Console e a WebApi usam essa camada, assim a lógica não fica repetida nos dois. Aqui também ficam o `TokenService`, que gera o JWT, e o hash de senha no `UsuarioService`.
- **`Diario`**: aplicação de console com menu, usa o `Diario.Service`.
- **`Diario.WebApi`**: disponibiliza os mesmos recursos via HTTP (Minimal APIs), também usando o `Diario.Service`. O grupo `/registros` exige autenticação JWT. Os modelos de entrada e saída ficam em `Dtos.cs`.
- **`frontend`**: aplicação Angular:

```
frontend/src/app/
├── app.component.ts              # componente raiz, renderiza <router-outlet>
├── app.routes.ts                 # rotas: /login e / (protegida por guard)
├── app.config.ts                 # providers globais (router, HttpClient com interceptor, hidratação SSR)
├── services/
│   ├── autenticacao.service.ts       # login, cadastro e armazenamento do token
│   ├── autenticacao.interceptor.ts   # adiciona o header Authorization nas requisições
│   └── autenticacao.guard.ts         # bloqueia a rota / sem token
└── components/
    ├── login/                    # tela de login e cadastro
    └── registros/
        ├── registros.component.ts    # lista os registros, abre o modal de criação e chama a API
        └── card-registro/
            ├── Registro.ts           # interface do registro no front
            └── card-registro.component.ts # exibe um registro
```

## Funcionalidades atuais

- CRUD de registros (inserir, listar, buscar por ID, atualizar e remover), sempre limitado aos registros do usuário logado
- Cadastro e login de usuários (`POST /usuarios/registrar`, `POST /usuarios/login`)
- Senhas salvas com hash (`PasswordHasher` do ASP.NET Core Identity). O banco não guarda a senha em texto puro e o login compara o hash
- Token JWT com claims (`ClaimTypes.NameIdentifier`, `ClaimTypes.Name`). O `usuarioId` das operações de registro sempre vem do token, nunca da URL ou do corpo da requisição, para que um usuário não acesse dados de outro (IDOR)
- A data do registro é definida pelo servidor (`DateTime.Now`, ao criar e ao editar), então o cliente não precisa enviar nem validar a data
- DTOs na entrada e na saída da API. O cliente só envia `titulo`/`conteudo` (registros) e `nome`/`senha` (usuários). Se `id`, `data` ou `usuarioId` vierem no corpo, são ignorados (proteção contra over-posting)
- Validações antes de salvar (título obrigatório com até 50 caracteres, conteúdo com até 3000 caracteres; nome de usuário obrigatório com até 50 caracteres, senha com no mínimo 6 caracteres)
- Middleware de tratamento de exceções: `ArgumentException` (erro de validação) retorna `400` com a mensagem; qualquer outro erro retorna `500` genérico, sem mostrar detalhes internos
- Rate limiting nos endpoints `/usuarios`: cada IP tem 5 tentativas e ganha 1 nova a cada 10 segundos. Passando disso, a API responde `429 Too Many Requests`, o que dificulta tentativas de descobrir senhas por força bruta
- Retry com backoff em falhas temporárias: o EF Core tenta de novo quando a conexão com o MySQL cai por um momento (`EnableRetryOnFailure`), e o front tenta carregar a lista de registros até 3 vezes (1s, 2s, 4s) quando o servidor está fora do ar ou responde `5xx`
- Front-end:
  - Tela de login e cadastro ligada aos endpoints de usuário, mostrando as mensagens de erro da API
  - Token JWT salvo no `localStorage` e enviado nas requisições por um interceptor HTTP
  - Rota de registros protegida por guard; se o token expirar ou for inválido (`401`), o usuário volta para o login
  - Lista de registros carregada ao abrir a página e criação de registro por modal (título e conteúdo)
  - Botão de sair (avatar no cabeçalho)

## Endpoints da WebApi

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `POST` | `/usuarios/registrar` | Não (com rate limit) | Cria um novo usuário |
| `POST` | `/usuarios/login` | Não (com rate limit) | Faz login e retorna o token JWT |
| `GET` | `/registros` | Sim (Bearer) | Lista os registros do usuário logado |
| `GET` | `/registros/{id}` | Sim (Bearer) | Busca um registro por ID (só se for do usuário logado) |
| `POST` | `/registros` | Sim (Bearer) | Cria um registro para o usuário logado e retorna `201` com o registro criado |
| `PUT` | `/registros/{id}` | Sim (Bearer) | Atualiza um registro do usuário logado |
| `DELETE` | `/registros/{id}` | Sim (Bearer) | Remove um registro do usuário logado |

Nos endpoints autenticados, envie o header:
```
Authorization: Bearer <token recebido no login>
```

## Contratos de requisição/resposta (DTOs)

Os endpoints recebem e retornam DTOs (`Diario.WebApi/Dtos.cs`), e não o model. Só os campos abaixo são aceitos. Outros campos enviados (`id`, `data`, `usuarioId`) são ignorados pelo servidor.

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
> Não envie `data`. Ela é sempre definida pelo servidor ao criar e ao editar (`DateTime.Now`).

**Resposta de um registro** (`GET`, `POST`) (`RegistroResponseDto`)
```json
{
  "id": 11,
  "titulo": "string",
  "data": "2026-10-21T21:14:09.366279",
  "conteudo": "string"
}
```
> `usuario` e `usuarioId` não são retornados. A propriedade `Usuario` do model `Registro` também tem `[JsonIgnore]`, então os dados do usuário não aparecem na resposta.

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

A connection string do MySQL e a chave do JWT não ficam no código. Elas são guardadas com [.NET User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), fora do repositório. Antes do primeiro `dotnet run`, configure as duas na sua máquina:

```bash
cd Diario.Data
dotnet user-secrets set "ConnectionStrings:Default" "server=localhost;database=MeuDiarioSenac;uid=root;pwd=SUA_SENHA_LOCAL"

cd ../Diario.WebApi
dotnet user-secrets set "JWTSettings:SecretKey" "$(openssl rand -base64 48)"
cd ..
```

> O `UserSecretsId` de cada projeto já está no `.csproj`, então basta rodar os comandos acima. Se alguma configuração estiver faltando, a aplicação mostra um erro dizendo qual é.

| Chave | Projeto | Em produção (variável de ambiente) |
|---|---|---|
| `ConnectionStrings:Default` | `Diario.Data` | `ConnectionStrings__Default` |
| `JWTSettings:SecretKey` | `Diario.WebApi` | `JWTSettings__SecretKey` |

> User Secrets serve só para desenvolvimento. Em servidor (Linux, Docker, nuvem), use as mesmas chaves como variáveis de ambiente, trocando os dois-pontos por dois underscores (`__`). Não é preciso mudar o código.

Depois, aplique as migrations:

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

Para rodar o **front-end** (com a WebApi rodando em `http://localhost:5109`):
```bash
cd frontend
npm install
npm start
```

Acesse `http://localhost:4200`, preencha usuário e senha, clique em "Cadastre-se" e depois em "Entrar".

O front chama a API pelo prefixo `/api`. O proxy de desenvolvimento (`frontend/src/proxy.conf.json`, configurado no `angular.json`) redireciona essas chamadas para `http://localhost:5109`, o que evita erro de CORS sem precisar configurar nada no back.

## Boas práticas aplicadas neste projeto (referência rápida)

Padrões que este repositório segue:

- **PascalCase** em projetos, pastas e classes (`Diario.Business`, não `diario.business`), que é a convenção do .NET.
- **Cada camada com sua função**: o Model não acessa o banco, o Data não valida regra de negócio e o Business não salva nada.
- **Validação lança exceção com mensagem**, em vez de retornar `bool` ou `null`, para quem chama saber qual foi o erro.
- **Um middleware para tratar exceções**, em vez de `try/catch` em cada endpoint. O status code e o formato do erro são definidos em um lugar só.
- **Dados definidos pelo servidor**: a data do registro e o `usuarioId` vêm do servidor e do token, nunca do corpo da requisição ou da URL.
- **DTOs separados do model**: a API define o que entra e o que sai, sem expor nem aceitar campos internos.
- **Senha com hash**: só o hash é salvo, usando uma implementação pronta da Microsoft.
- **Credenciais fora do código** (User Secrets, nunca commitadas). Cada máquina configura as suas.
- **Retry só onde é seguro repetir**: o front repete apenas a listagem (`GET`) e nunca a criação (`POST`), para não duplicar registros.
- **Migrations para versionar o banco**, sem alterar tabelas manualmente.
- **Poucas dependências**: só entra biblioteca quando é necessária (os pacotes de User Secrets e hash de senha são oficiais da Microsoft).
- **Standalone components com `imports` explícito**: cada componente declara do que depende.
- **Um componente por pasta**, com seus arquivos `.ts`, `.html`, `.css` e `.spec.ts`.
- **Interface TypeScript para o modelo** (`Registro.ts`) em vez de `any`, para o editor apontar campos errados.
- **Proxy de desenvolvimento** em vez de colocar a URL completa da API no componente, facilitando trocar de ambiente.
- **Interceptor e guard** cuidam da autenticação no front, então os componentes não precisam enviar o token nem verificar o login.

## Pendências conhecidas

- O front-end ainda não permite editar nem remover registros (os endpoints `PUT`/`DELETE` já existem no back)
- Specs do front-end ainda vazios e nenhum teste automatizado no back-end
- Falta documentação interativa da API (OpenAPI), pipeline de CI e `docker-compose` para subir banco e API juntos
- O `DbContext` é criado com `new` dentro de cada DAO, em vez de usar injeção de dependência
