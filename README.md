# AnubisLightGRFEditor

Programa para Windows que muda o tamanho de **monstros** e **drops** em uma GRF de Ragnarok Online. Também põe, troca ou tira o **marcador** que aparece por cima dos drops, como seta e balão SSR. Salva na própria GRF.

![Tela do programa](docs/imagens/tela.png)

| Nº | O que é |
| --- | --- |
| 1 | Abre a GRF |
| 2 | Alterna entre **MONSTROS** e **DROPS** |
| 3 | Busca por nome. Não precisa de acento |
| 4 | Filtra os monstros por mapa |
| 5 | Barra amarela: arraste para mudar o tamanho |
| 6 | Tamanho por setas, slider, número digitado ou valores prontos |
| 7 | Mapas do monstro. Em DROPS, aqui ficam os marcadores |
| 8 | Aplica só ao sprite aberto ou a todos os marcados |
| 9 | Salva na GRF. O número mostra quantas mudanças há |

**Amarelo sempre quer dizer "alterado".**

## Baixar

Baixe o `AnubisLightGRFEditor.zip` na página de [Releases](https://github.com/tassiocarlini/AnubisLightGRFEditor/releases/latest), extraia para uma pasta e abra o `AnubisLightGRFEditor.exe`.

## Antes de começar

- **Faça uma cópia da GRF** e trabalhe na cópia.
- **Veja se o seu servidor permite GRF modificada.** Alguns proíbem e podem punir a conta.
- Requisito: Windows 10 ou 11. Não precisa instalar nada.

O programa não tem assinatura digital. Se o Windows avisar, clique em **Mais informações** e em **Executar assim mesmo**.

## Mudar o tamanho de um monstro

1. Clique em **Abrir GRF** e escolha o arquivo.
2. Clique em **MONSTROS** e busque o nome.
3. Clique no monstro. O centro mostra o original e o editado lado a lado.
4. Escolha o tamanho, de 25% a 300%.
5. Se o monstro ficar afundado ou flutuando, ajuste a **Altura do chão**.
6. Clique em **Salvar GRF**.

100% é o tamanho que o sprite tinha na GRF antes da primeira mudança feita com o programa.

## Filtrar monstros por mapa

Em **MONSTROS**, clique em **Todos os mapas** e digite o nome ou o código do mapa. O número entre colchetes é a quantidade de monstros. Para tirar o filtro, clique no **X**.

![Filtro por mapa](docs/imagens/filtro-mapa.png)

Nem todo monstro tem mapa conhecido. Os mapas vêm da GRF, quando ela tem os dados de navegação, ou de uma base do rAthena, que pode ser diferente do seu servidor.

## Mudar vários de uma vez

1. Marque as caixas na lista, ou clique em **Marcar todos**. Ele marca só o que o filtro está mostrando.
2. Em **Aplicar em**, clique em **Marcados**.
3. Escolha o tamanho. Ele vale para todos os marcados.

![Vários monstros marcados](docs/imagens/varios.png)

## Pôr uma seta ou um balão em um drop

1. Clique em **DROPS** e escolha o item.
2. Em **Marcador acima do item**, clique no marcador.
3. Ajuste o tamanho dele no **−** e no **+**. O tamanho do item não muda.

![Marcador em um drop](docs/imagens/marcador.png)

- **Original** mantém o que o item já tinha.
- **Nenhum** tira o marcador.
- **De outra GRF…** traz marcadores de outra GRF, sem alterá-la.

## Salvar

**Feche o jogo antes de salvar.** O programa mostra a lista do que vai mudar e pede confirmação.

![Confirmação ao salvar](docs/imagens/salvar.png)

Ao salvar, o programa cria a pasta `<nome da GRF>.originais` ao lado da GRF. **Não apague essa pasta:** sem ela, não dá para voltar ao original. Se mover a GRF, leve a pasta junto.

## Desfazer

- **Desfazer** e **Refazer** andam uma mudança por vez.
- **Voltar ao original** recupera o sprite, mesmo dias depois. Clique em **Salvar GRF** para gravar.
- **Só alterados** mostra tudo o que você já mudou.

## Nomes em português

No fim da lista, clique em **escolher pasta do jogo** e indique a pasta que contém a pasta `System`. O programa só lê os nomes dos itens e dos mapas.

## Atalhos

| Tecla | Ação |
| --- | --- |
| Ctrl+O | Abrir GRF |
| Ctrl+S | Salvar GRF |
| Ctrl+Z e Ctrl+Y | Desfazer e refazer |
| Setas, com o slider ativo | Muda 1% |
| Espaço, na lista | Marca ou desmarca |

## Problemas comuns

| Mensagem ou situação | O que fazer |
| --- | --- |
| "A GRF está em uso por outro programa" | Feche o jogo e outros editores de GRF |
| "A GRF mudou desde que foi aberta" | Abra a GRF de novo e refaça a mudança |
| "Está protegido e não pode ser editado" | O sprite é criptografado. O programa não abre esse tipo |
| A mudança não aparece no jogo | Confira se o servidor carrega essa GRF e se outra não tem prioridade |
| O tamanho voltou ao normal | Uma atualização do jogo trocou o sprite. Aplique de novo |

## Limites

- Abre GRF das versões 0x200 (até 4 GB) e 0x300 (sem esse limite).
- Não abre arquivos criptografados.

## Para desenvolvedores

C#, Windows Forms e .NET Framework 4.8, sem pacotes externos.

- `Motor`: leitura e gravação de GRF, `.act`, `.spr` e `.lub`
- `Janela`: a interface
- `Testes`: testes sobre uma cópia temporária de uma GRF
- `Dados`: nomes, mapas e marcadores embutidos

`compilar.sh` roda no Ubuntu 24.04 com o SDK do .NET 8 e o `mono-devel`:

    ./compilar.sh
    mono saida/Testes.exe /caminho/arquivo.grf

Alguns testes esperam sprites específicos, listados no começo de `Testes/Testes.cs`. Outra GRF pode falhar neles.

## Licença

O código usa a licença [GPL-3.0](LICENSE). Você pode usar, mudar e distribuir, mantendo a mesma licença.

Os nomes e mapas em `Dados/base.txt.gz` vêm do [rAthena](https://github.com/rathena/rathena), também GPL-3.0, e são gerados por `Dados/gerar.py`.

As imagens dos marcadores em `Dados/marcadores.bin` não fazem parte dessa licença.

Ragnarok Online e seus sprites pertencem à Gravity. Este projeto não tem ligação com ela.
