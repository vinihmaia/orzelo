# Orzelo

Programa para Windows que ajuda pequenos prestadores de serviço a fazer orçamentos, imprimir, enviar ao cliente e controlar os pagamentos.

O nome junta **orçamento** e **zelo**. Foi pensado também para quem tem pouca prática com computador: o modo fácil faz uma pergunta por tela, com letras e botões grandes.

> Em desenvolvimento. Ainda não há instalador.

## O que ele faz

**Modo fácil**
- Orçamento em 3 passos: cliente, serviços e conferência
- Pesquisa de ramo sem se importar com acento e com apelidos ("faxina" encontra Diarista)
- Continua de onde parou se o programa for fechado
- Imprime, gera PDF ou abre a conversa no WhatsApp com o orçamento escrito
- Registra pagamentos e emite recibo

**Modo completo**
- Painel com valores em aberto, aprovados e a receber
- Cadastro de clientes, com histórico, e de serviços, com custo e lucro
- Orçamentos com desconto, validade, fotos e situação (rascunho, enviado, aprovado, recusado e vencido)
- PDF com logo, cor da marca e QR Code do Pix
- Recibo com valor por extenso
- Recebimentos parciais e agenda de serviços aprovados
- PDF em português, inglês e espanhol, com valores em real, dólar ou euro
- 68 ramos com sugestões de serviços
- Tema claro e escuro

## Tecnologias

| Parte | Usado |
| --- | --- |
| Linguagem e telas | C# e WPF, no .NET 10 |
| Banco de dados | SQLite criptografado (SQLite3 Multiple Ciphers) |
| PDF | QuestPDF |
| QR Code | QRCoder |

## Como rodar

Você precisa de Windows 10 ou 11 e do [SDK do .NET 10](https://dotnet.microsoft.com/download).

```powershell
git clone <endereço-do-repositório>
cd Orzelo
dotnet run
```

Na primeira vez, o .NET baixa os componentes, então é preciso ter internet. Depois disso, o programa funciona sem internet, menos o botão do WhatsApp.

## Organização do código

```
Orzelo/
├── Data/        Banco de dados e gravação de cada cadastro
├── Servicos/    Regras: contas, PDF, Pix, backup, busca e tema
├── Telas/       Janelas e telas (XAML e C#)
├── App.xaml     Cores e estilos gerais
└── MainWindow   Janela principal, menu e troca de modo
```

## Onde ficam os dados

Tudo fica no computador de quem usa, em `%LOCALAPPDATA%\Orzelo`, fora da pasta do código. O programa não envia dados para nenhum servidor próprio.

## Segurança

- Banco de dados criptografado, com chave protegida pelo Windows (DPAPI)
- Senhas nunca gravadas, só o resultado do PBKDF2-SHA256 com 600.000 repetições
- Bloqueio temporário depois de 5 senhas erradas e bloqueio por inatividade
- Backup protegido por senha, com AES-GCM
- Troca da chave Pix só com a senha

**Atenção:** sem um backup com senha, formatar o Windows significa perder os dados. Se a senha do backup for esquecida, não há como recuperar.

## Limites

- O recibo não substitui a nota fiscal.
- O QR Code do Pix é gerado no computador, e o programa não sabe se o pagamento foi feito.
- O PDF não é anexado sozinho no WhatsApp.

## Próximos passos

- [ ] Modelos de orçamento prontos
- [ ] Relatório de lucro por mês
- [ ] Lembrete de retorno ao cliente
- [ ] Programa em outros idiomas
- [ ] Instalador

## Licença

Copyright © 2026 Vinicius Maia. Todos os direitos reservados.

Os componentes de terceiros seguem as próprias licenças. O QuestPDF é usado na licença Community, gratuita para pessoas e empresas com faturamento anual abaixo de US$ 1 milhão.

## Contato

Vinicius Maia · [vitrapi.com](https://www.vitrapi.com/) · [LinkedIn](https://www.linkedin.com/in/vini-maia/)