# GTA V 4 Players Offline (Local Co-op Mod)

Mod de co-op local offline para GTA V Legacy (ScriptHookV + ScriptHookVDotNet), com suporte a 2-4 jogadores em split-screen.

## Estado atual (hotfixes)
- Correções de crash/fatal aplicadas (remoção de natives inválidas em builds Legacy/GTA5 atuais).
- P1-P4 com cores/blips no minimapa:
  - P1 vermelho, P2 azul, P3 verde, P4 amarelo
- P3/P4 com suporte básico de combate/armas/entrada em veículo (melhorado, mas ainda não 100% paridade com P2)
- Sincronização de vida/armadura entre players (mesma saúde para os 4)
- Supressão de polícia/wanted durante coop/PvP (modo seguro)
- Controles (menu/config): P1 = Pad1 + teclado/mouse, P2 = Pad2, P3 = Pad3 (e P4 quando configurado)

## Importante (limitações atuais)
- **Auto-respawn (10s morte / 15s prisão) está temporariamente desativado** no hotfix atual para evitar crashes por natives inválidas.
- **3-4 controles XInput (1 controle por player completo)** requer `XInputBlock4P.asi` (protocolo v3).
- O `XInputBlock.asi` antigo (1 slot) só bloqueia 1 controle por vez.
- O código atual já suporta protocolo v3 (bitmap) e mantém compatibilidade padrão com o ASI antigo (`XInputBlockProtocol=2` no INI).

## Instalação (rápida)
1. Instale ScriptHookV e ScriptHookVDotNet compatíveis com sua versão do GTA V Legacy.
2. Copie os arquivos do mod para a pasta do GTA V (raiz e `scripts\`).
3. Garanta os deps em `scripts\` (NativeUI, SharpDX, SharpDX.DirectInput).
4. Configure `scripts\OfflineCoop.ini` (`NumPlayers=2/3/4`).
5. Inicie o jogo em modo história/offline.
6. Use o menu do mod (PageUp) para spawnar/gerenciar P2-P4.

## XInput (3-4 controles)
- Padrão (compatível com ASI antigo): `XInputBlockProtocol=2`
- Para bloqueio multi-slot (P2+P3+P4), compile/use `src/xinputblock4p.cpp` como `XInputBlock4P.asi` e defina:
  - `XInputBlockProtocol=3` em `scripts\OfflineCoop.ini`

## Build do código (fonte)
Projeto: `src/OfflineCoopSrc/OfflineCoop.csproj`

```powershell
dotnet build src/OfflineCoopSrc/OfflineCoop.csproj -c Release -o build_out
```

Depois copie `build_out\OfflineCoop.dll` para:
`<GTA V>\scripts\OfflineCoop.dll`

## Notas
- Mod para uso offline.
- Se houver crash, verifique `ScriptHookV.log` e `ScriptHookVDotNet.log` na pasta do GTA V.

## Modelo customizado Bummy (GTA VI / VODKA -> GTA V)
- O pacote `Bummy-VODKA` fornece `Bummy-fitted.glb` + `Bummy.character` (formato GTA VI), **nao** `.yft/.ytd` do GTA V.
- O mod agora tem suporte dedicado: `[CustomModels] BummyModel = bummy` e `AutoApplyBummy` no INI,
  mais os itens **Aplicar Bummy no jogador alvo** e **Aplicar Bummy em todos (P1-P4)** no menu `Trocar Personagem`.
- Para funcionar, e necessario converter o GLB para `bummy.yft` + `bummy.ytd` (Blender + Sollumz, retarget do esqueleto) e instalar no GTA V.
- Guia completo: `docs/BUMMY_GTA5.md` (ou `BUMMY-GTA5.md` no pacote).
