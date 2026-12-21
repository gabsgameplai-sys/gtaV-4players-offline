# GTA V 4 Players Offline (Local Co-op Mod)

Mod de co-op local offline para GTA V Legacy (ScriptHookV + ScriptHookVDotNet), com suporte a 2-4 jogadores em split-screen.

## O que este update inclui
- P1-P4 com cores/blips no minimapa:
  - P1 vermelho, P2 azul, P3 verde, P4 amarelo
- P3/P4 com suporte de combate/armas/veículo mais completo (baseado no sistema do mod)
- Sincronização de vida/armadura entre players (mesma saúde para os 4)
- Correção para PvP entre players não ativar polícia/wanted durante o coop
- Auto-respawn:
  - Morte: 10s
  - Preso pela polícia: 15s

## Instalação (rápida)
1. Instale ScriptHookV e ScriptHookVDotNet (compatíveis com sua versão do GTA V Legacy).
2. Copie os arquivos do mod para a pasta do GTA V (raiz e `scripts\`).
3. Inicie o jogo em modo história/offline.
4. Use o menu do mod (tecla configurada no mod) para spawnar/gerenciar P2-P4.

## Build do código (fonte)
Projeto: `src/OfflineCoopSrc/OfflineCoop.csproj`

Exemplo (Windows, .NET SDK + referência ao ScriptHookVDotNet):
```powershell
dotnet build src/OfflineCoopSrc/OfflineCoop.csproj -c Release -o build_out
```

Depois copie `build_out\OfflineCoop.dll` para:
`<GTA V>\scripts\OfflineCoop.dll`

## Notas
- Este mod é para uso offline.
- Se a polícia/prisão não for detectada em algum caso específico, ajuste o critério de detecção no código (há diferenças entre cenas do GTA V).
