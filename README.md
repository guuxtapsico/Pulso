# Pulso

Monitor de hardware com overlay para Windows x64. Escolha os sensores, ajuste a escala e use **F8** para mostrar ou ocultar as leituras sobre o jogo.

[**Baixar Pulso 1.2.0 para Windows x64**](https://github.com/guuxtapsico/Pulso/releases/download/v1.2.0/Pulso-1.2.0-win-x64.zip) · [Versões](https://github.com/guuxtapsico/Pulso/releases)

![Prévia do overlay com uso da CPU, temperatura e tensão da GPU e memória em uso](docs/overlay.png)

## Como usar

1. Extraia o ZIP inteiro. Mantenha a pasta `Motores` ao lado de `Pulso.exe`.
2. Abra `Pulso.exe`. A instalação do driver PawnIO é opcional. Para usar os sensores internos do processador e a captura de FPS, confirme a solicitação de administrador do Windows.
3. Expanda as categorias e marque os indicadores. Em **Sensores avançados**, use **Todas as tensões** para selecionar as leituras disponíveis em volts.
4. Ajuste monitor, posição, escala de 50% a 200%, opacidade e atalho no painel. Prefira jogos em janela sem bordas.

Minimizar mantém o programa na bandeja do Windows. Abrir o executável novamente restaura o painel. Se você recusar a permissão do Windows, pode usar **Ativar sensores** depois.

## Leituras

- **CPU** com uso por núcleo e thread, frequências estimadas pelo Windows, temperatura, tensão e potência.
- **GPU NVIDIA** com uso, clocks, temperatura, potência, tensão, ventoinha e VRAM.
- **Jogos** com FPS, tempo de quadro e 1% low pelo PresentMon.
- **RAM, discos, rede e sistema** com leituras ao vivo e gravação em CSV.

O suporte varia conforme a placa e o driver. O símbolo ≈ indica uma estimativa. Um traço indica ausência de leitura. As preferências e gravações ficam em `%LOCALAPPDATA%\Pulso`.

## Compilar

Use Windows x64, PowerShell e .NET Framework 4.8 com WPF. Na raiz do repositório, execute os comandos abaixo.

```powershell
.\Fonte\Build.ps1
.\Fonte\bin\Pulso.exe
```

Na primeira compilação, o script baixa as dependências oficiais e confere os hashes SHA-256. A compilação não instala drivers. Para executar os testes de interface, use uma pasta de saída separada.

```powershell
.\Fonte\Build.ps1 -dest bin-teste -TestUI
.\Fonte\bin-teste\Pulso.exe --test
```

## Componentes

[LibreHardwareMonitor 0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/tag/v0.9.6), [Intel PresentMon 2.6.1](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1) e [PawnIO 2.2.0](https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0). Consulte os [créditos e licenças](Fonte/Componentes.txt).
