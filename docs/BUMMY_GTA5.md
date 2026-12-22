# Bummy (GTA VI / VODKA) no mod GTA V

## O que o pacote `D:\Bummy-VODKA` contem
- `Bummy-fitted.glb`: glTF 2.0 (264.128 vertices, 1 mesh, 1 material, 3 texturas PNG, 899 ossos / skin)
- `mods\Custom Characters\Bummy.character`: `GTA6CHAR` v1 (chunks `9FPR` e `IMG1` + o `.glb` embutido) — formato do VicePeds/VODKA para GTA VI
- `mods\*.dll/.asi`: ViceHook/VicePeds/CustomCharacters para GTA VI

**Nao e possivel copiar esses arquivos diretamente para o GTA V.** O GTA V carrega peds apenas como
recursos RPF `.yft` (fragmento/drawable + esqueleto) e `.ytd` (dicionario de texturas).

## Suporte adicionado ao mod co-op (GTA V)
`OfflineCoop.ini`:
```ini
[CustomModels]
BummyModel = bummy
AutoApplyBummy = 0
```
- `BummyModel`: nome do modelo GTA V (hash via GET_HASH_KEY). Padrao `bummy`.
- `AutoApplyBummy = 1`: aplica automaticamente o Bummy a todos os jogadores ao dar spawn (`N`).

Menu `PageUp` > `Trocar Personagem`:
- **Aplicar Bummy no jogador alvo** (P1/P2/P3/P4 conforme "Jogador" — use o item "Digitar nome do modelo" com `bummy` tambem funciona)
- **Aplicar Bummy em todos (P1-P4)**

Se o modelo nao estiver instalado no GTA V, o mod avisa:
`Modelo 'bummy' nao encontrado. Instale o .yft convertido no GTA V (veja README).`

## Como obter `bummy.yft` + `bummy.ytd` (conversao)
1. Instale **Blender 4.x** + **Sollumz** (exportador/importador de `.yft`/`.ytd`) e **OpenIV**.
2. No OpenIV, extraia um ped vanilla de referencia (ex.: `player_zero.yft` / `player_zero.ytd` ou
   `s_m_y_cop_01.yft` / `s_m_y_cop_01.ytd` de `x64e.rpf\models\cdimgs\...`).
3. No Blender: importe `Bummy-fitted.glb` e importe o `.yft` vanilla com Sollumz (para ter o esqueleto GTA V).
4. Faca **retarget/rebind** dos 899 ossos do GLB para o esqueleto do ped GTA V
   (os nomes `SKEL_*` ajudam, mas o GTA V tem menos ossos; use Data Transfer/Automatic Weights
   e reduza a malha para uma contagem compativel, idealmente < 100k vertices).
5. Exporte `bummy.yft` (fragmento de ped) com Sollumz e crie `bummy.ytd` com as 3 texturas PNG
   (baseColor, normal, metallicRoughness; compacte para DXT/BC como o GTA V espera).
6. Instale no GTA V de uma das formas:
   - **Mais simples (substituicao):** sobrescreva `s_m_y_cop_01.yft` + `s_m_y_cop_01.ytd` via OpenIV (faca backup) e use `BummyModel = s_m_y_cop_01`.
   - **Add-on (recomendado):** coloque `bummy.yft` + `bummy.ytd` em `dlcpacks\bummy\dlc.rpf\...`, adicione a linha `<Item>dlcpacks:/bummy/</Item>` em `update\update.rpf\common\data\dlclist.xml` e registre o ped em `peds.meta`, mantendo `BummyModel = bummy`.
7. Reinicie o GTA V e use o menu do mod para aplicar o Bummy em P1-P4.

## Notas
- O esqueleto e a escala precisam bater com o ped GTA V, senao o personagem aparece deformado ou o jogo crasha.
- O modelo original do GTA VI nao inclui animacoes GTA V; ele usa as animacoes do ped GTA V escolhido na instalacao.
