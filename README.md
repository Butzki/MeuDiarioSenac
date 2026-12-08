# MeuDiarioSenac

Aplicação full-stack de diário pessoal, com cadastro e login de usuários e CRUD de registros. Back-end em C#/.NET com Entity Framework Core e MySQL, front-end em Angular.

## Sobre

Trabalho da disciplina de Desenvolvimento de Sistemas no SENAC. Toda a turma desenvolvia o mesmo sistema, cada um no seu projeto, com apoio dos colegas e do professor em tempo real. Aprendemos a trabalhar em conjunto, de forma básica, testando cada implementação: começamos por uma interface no terminal, depois criamos as migrations para persistir os dados, o front-end e a integração com a API. Em seguida testamos a API e as regras de negócio no back e no front, e estudamos os conceitos dos objetos usados no projeto.

O resultado é um sistema que recebe os dados do usuário, confere se eles seguem as regras e os mantém salvos. O tema de diário é o contexto do exercício; a mesma estrutura serviria para outros tipos de cadastro.

## Telas

| Login | Registros | Novo registro |
|---|---|---|
| ![Tela de login](docs/img/login.png) | ![Lista de registros](docs/img/registros.png) | ![Modal de novo registro](docs/img/modal.png) |

## Tecnologias

| Tecnologia | Uso neste projeto |
|---|---|
| **.NET 9 / C#** | Linguagem e runtime do back-end |
| **ASP.NET Core Minimal APIs** | Endpoints HTTP (`Diario.WebApi`) |
| **Entity Framework Core 9 (Pomelo.MySql)** | ORM e migrations |
| **MySQL** | Banco de dados |
| **JWT** | Autenticação dos endpoints de registros |
| **Angular 18** | Front-end com standalone components |
| **RxJS** | Chamadas HTTP do front |

## Estrutura do projeto

O projeto é dividido em camadas, e cada uma só referencia as camadas abaixo dela:

```
Diario            (Console)   ─┬─→ Diario.Business ─┬─→ Diario.Model
Diario.WebApi      (API)      ─┤                    │
                                ├─→ Diario.Data ──────┘
                                └─→ Diario.Service ──┬─→ Diario.Business
                                                       ├─→ Diario.Data
                                                       └─→ Diario.Model

frontend           (Angular)  ──HTTP──→ Diario.WebApi
```

- **`Diario.Model`**: entidades `Registro` e `Usuario`.
- **`Diario.Data`**: `DbContext` do EF Core e DAOs.
- **`Diario.Business`**: regras de validação.
- **`Diario.Service`**: junta validação e persistência; gera o token JWT e o hash de senha.
- **`Diario`**: aplicação de console com menu.
- **`Diario.WebApi`**: API HTTP, com os DTOs em `Dtos.cs`.
- **`frontend`**: aplicação Angular, com telas em `components/` e autenticação (service, interceptor e guard) em `services/`.

## Funcionalidades atuais

Back-end:
- CRUD de registros, sempre limitado ao usuário logado
- Cadastro e login de usuários, com senha salva em hash (`PasswordHasher`)
- Token JWT; o `usuarioId` das operações vem do token, nunca da URL ou do corpo
- Data do registro definida pelo servidor ao criar e ao editar
- DTOs na entrada e na saída da API
- Validações: título obrigatório com até 50 caracteres, conteúdo com até 3000; nome de usuário obrigatório com até 50 caracteres, senha com no mínimo 6
- Erros de validação retornam `400` com a mensagem; outros erros retornam `500` genérico
- Rate limiting nos endpoints `/usuarios` (5 tentativas por IP, 1 nova a cada 10 segundos)
- Nova tentativa automática de conexão com o MySQL (`EnableRetryOnFailure`)

Front-end:
- Login e cadastro, com as mensagens de erro da API
- Token salvo no `localStorage` e enviado por interceptor HTTP
- Rota de registros protegida por guard; token inválido (`401`) volta para o login
- Lista de registros, com até 3 novas tentativas se o servidor falhar
- Criação de registro por modal
- Botão de sair

## Endpoints da WebApi

| Método | Rota | Autenticação | Descrição |
|---|---|---|---|
| `POST` | `/usuarios/registrar` | Não (com rate limit) | Cria um novo usuário |
| `POST` | `/usuarios/login` | Não (com rate limit) | Faz login e retorna o token JWT |
| `GET` | `/registros` | Sim (Bearer) | Lista os registros do usuário logado |
| `GET` | `/registros/{id}` | Sim (Bearer) | Busca um registro do usuário logado por ID |
| `POST` | `/registros` | Sim (Bearer) | Cria um registro e retorna `201` |
| `PUT` | `/registros/{id}` | Sim (Bearer) | Atualiza um registro do usuário logado |
| `DELETE` | `/registros/{id}` | Sim (Bearer) | Remove um registro do usuário logado |

Nos endpoints autenticados, envie o header:
```
Authorization: Bearer <token recebido no login>
```

## Contratos de requisição/resposta (DTOs)

Só os campos abaixo são aceitos; outros campos enviados são ignorados.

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

**Resposta de um registro** (`RegistroResponseDto`)
```json
{
  "id": 11,
  "titulo": "string",
  "data": "2026-10-21T21:14:09.366279",
  "conteudo": "string"
}
```

**Resposta de erro** (`400`)
```json
{
  "erro": "O título não pode estar vazio ou nulo."
}
```

## Como rodar

### Pré-requisitos

- .NET SDK 9
- MySQL Server rodando localmente
- `dotnet-ef`:
  ```bash
  dotnet tool install --global dotnet-ef
  ```
- Node.js e npm

### Passo a passo

```bash
git clone https://github.com/Butzki/MeuDiarioSenac.git
cd MeuDiarioSenac
dotnet restore
```

### Configuração do ambiente (uma vez por máquina)

A connection string e a chave do JWT ficam em [.NET User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), fora do repositório:

```bash
cd Diario.Data
dotnet user-secrets set "ConnectionStrings:Default" "server=localhost;database=MeuDiarioSenac;uid=root;pwd=SUA_SENHA_LOCAL"

cd ../Diario.WebApi
dotnet user-secrets set "JWTSettings:SecretKey" "$(openssl rand -base64 48)"
cd ..
```

> Em servidor, use variáveis de ambiente: `ConnectionStrings__Default` e `JWTSettings__SecretKey`.

Aplique as migrations:

```bash
cd Diario.Data
dotnet ef database update
cd ..
```

Para rodar a **WebApi** (`http://localhost:5109`):
```bash
dotnet run --project Diario.WebApi
```

Para rodar o **Console**:
```bash
dotnet run --project Diario
```

Para rodar o **front-end** (`http://localhost:4200`, com a WebApi rodando):
```bash
cd frontend
npm install
npm start
```

No front, preencha usuário e senha, clique em "Cadastre-se" e depois em "Entrar". As chamadas para `/api` são redirecionadas para a WebApi pelo proxy em `frontend/src/proxy.conf.json`.

## Pendências conhecidas

- O front-end ainda não permite editar nem remover registros (os endpoints `PUT`/`DELETE` já existem no back)
- Os testes do front-end só verificam se cada componente abre; faltam testes das regras e das chamadas à API. O back-end ainda não tem testes automatizados
- Falta documentação da API (OpenAPI), pipeline de CI e `docker-compose` para subir banco e API juntos
- O `DbContext` é criado com `new` dentro de cada DAO, em vez de usar injeção de dependência

## Autor

Fernando Butzki ([LinkedIn](https://www.linkedin.com/in/fernandobutzki/))
