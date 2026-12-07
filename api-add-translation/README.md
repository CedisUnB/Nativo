# Munduruku Import API (.NET)

API em **.NET 10 (ASP.NET Core)** para ler arquivos de traduções (tabelas Markdown de 2 ou 4 colunas, `.txt`, `.csv` ou `.tsv`) e importar os pares válidos para o **Firebase Firestore** seguindo exatamente a estrutura usada pela API Python do projeto (`discurso` e `traducao`).

## Estrutura

```text
api-add-translation/
├── Munduruku.ImportApi.slnx
├── data/
│   └── traducoes_munduruku.md       # Tabela Mõnjoroko salva como exemplo pronto para upload
├── src/Munduruku.ImportApi/         # Projeto Web API
└── tests/Munduruku.ImportApi.Tests/ # Testes unitários e de integração (xUnit)
```

## Configuração (Firebase + JWT)

### Firebase (HML / PRD)
Por padrão, o `appsettings.json` aponta para `Firebase:Environment = "HML"`.

A API resolve as credenciais nesta ordem:
1. `Firebase:CredentialsJson` (via configuração ou env `Firebase__CredentialsJson`)
2. Variável de ambiente `FIREBASE_KEY_JSON_HML` (quando `HML`) ou `FIREBASE_KEY_JSON` (quando `PRD`)
3. Arquivo JSON em `Firebase:CredentialsPath` ou variável `GOOGLE_APPLICATION_CREDENTIALS`
4. Fallback automático para `api/.env` no repositório (lendo `FIREBASE_KEY_JSON_HML` em `HML` ou `FIREBASE_KEY_JSON` em `PRD`)

### Autenticação JWT (`usuario_id`)
O endpoint `POST /api/traducoes/importar` exige um token JWT válido no cabeçalho `Authorization: Bearer <token>` (o mesmo token gerado em `/api/auth/login` da API Python) e grava automaticamente a claim `usuario_id` do token em cada tradução importada.

O segredo `JWT_SECRET` é resolvido nesta ordem:
1. `Jwt:Secret` (via configuração ou env `Jwt__Secret`)
2. Variável de ambiente `JWT_SECRET`
3. Fallback automático para `api/.env` no repositório

Para rodar apontando para **Produção (`PRD`)**:

```powershell
$env:Firebase__Environment="PRD"
dotnet run --project src/Munduruku.ImportApi
```

## Como executar

A partir da pasta `api-add-translation`:

```powershell
dotnet run --project src/Munduruku.ImportApi
```

- Swagger UI: `http://localhost:5050/swagger` (clique em **Authorize** para colar o token JWT)
- Health check: `http://localhost:5050/health`

## Endpoints

### `POST /api/traducoes/preview`
Recebe o arquivo via `multipart/form-data`, faz o parsing completo e retorna todos os pares válidos e as entradas ignoradas (ex.: palavras sem tradução) **sem gravar no Firestore**. Se um Bearer token válido for enviado, também exibe o `usuarioId` extraído.

### `POST /api/traducoes/importar` *(requer Bearer JWT)*
Recebe o arquivo via `multipart/form-data` e persiste os pares válidos nas coleções `discurso` e `traducao` do Firestore:
- **Registra automaticamente `usuario_id`** extraído da claim `usuario_id` do token JWT autenticado
- **Reaproveita** documentos existentes em `discurso` (mesmo `texto` + `idioma`)
- **Evita duplicatas** em `traducao` (mesmo `discurso_id` + `texto` + `idioma`), permitindo reexecutar a importação com segurança
- **Ignora** cabeçalhos de letras (ex.: `A`, `B`, `Ǧ`) e linhas sem tradução (listadas em `ignorados`)

Campos do formulário (`multipart/form-data`):

| Campo | Obrigatório | Padrão | Descrição |
| --- | --- | --- | --- |
| `arquivo` | Sim | — | Arquivo `.md`, `.txt`, `.csv` ou `.tsv` (máx. 10 MB) |
| `idiomaDiscurso` | Não | `munduruku` | Idioma da 1ª coluna |
| `idiomaTraducao` | Não | `português` | Idioma da 2ª coluna |
| `categoria` | Não | `outros` | Categoria salva em `discurso_categoria` |
| `inverterColunas` | Não | `false` | Se `true`, usa coluna 2 como `discurso` e coluna 1 como `traducao` |
| `dryRun` | Não | `false` | Se `true`, apenas simula sem gravar no banco |

Exemplo com `curl`:

```bash
# 1. Pré-visualizar sem gravar no banco
curl -X POST http://localhost:5050/api/traducoes/preview \
  -F "arquivo=@data/traducoes_munduruku.md"

# 2. Importar para o Firestore autenticando com o token JWT do login
curl -X POST http://localhost:5050/api/traducoes/importar \
  -H "Authorization: Bearer SEU_TOKEN_JWT" \
  -F "arquivo=@data/traducoes_munduruku.md" \
  -F "categoria=outros"
```

## Testes

```powershell
dotnet test
```
