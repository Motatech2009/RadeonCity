# Radeon City para Linux · experimental

Este kit de linha de comando usa o motor oficial do Sherex AMD 2.5.28 com umu e Proton. Depois da importação, o motor fica em `runtime/Sherex-AMD-2.5.28` dentro do kit. O ZIP contém o lançador em Python, os scripts Linux oficiais e a documentação.

## Instalação e abertura

1. Extraia o ZIP do Radeon City para uma pasta local do Linux onde você possa gravar, preferencialmente no sistema de arquivos da sua pasta pessoal. Instale Python 3.8 ou posterior, Bash, coreutils, grep, [umu-launcher](https://github.com/Open-Wine-Components/umu-launcher), Proton Experimental ou [GE-Proton](https://github.com/GloriousEggroll/proton-ge-custom) recente e um driver Vulkan de 64 bits. O motor requer CPU x86-64 com AVX2. Na RX 7600, use Mesa RADV e confira a GPU em `vulkaninfo --summary`.
2. Abra um terminal na pasta `RadeonCity_Linux_Experimental`. Baixe [Sherex-AMD-2.5.28-win64.zip](https://github.com/lyrio4148-code/Sherex-AMD/releases/download/2.5.28/Sherex-AMD-2.5.28-win64.zip) da release oficial e informe o caminho do ZIP completo. Separe pelo menos 1 GiB livre para importação e espaço adicional para o prefixo e cache do Proton.

   ```bash
   python3 radeon-city.py importar "$HOME/Downloads/Sherex-AMD-2.5.28-win64.zip"
   python3 radeon-city.py checar
   ```

3. Se a verificação indicar falta do compilador de shaders da Microsoft, instale `curl` e `cabextract` pelo gerenciador de pacotes da sua distribuição e rode estes comandos. O procedimento upstream baixa do SDK oficial da Microsoft, confere os hashes do pacote e do DLL e instala o DLL na cópia privada do motor.

   ```bash
   python3 radeon-city.py compilador
   python3 radeon-city.py checar
   ```

4. Informe a pasta do jogo ou o caminho do executável da sua instalação. A prévia mostra o comando final e as configurações. Na primeira abertura o umu pode baixar seu ambiente Steam Runtime e inicializar o prefixo.

   ```bash
   python3 radeon-city.py previa "/caminho/para/o/jogo"
   python3 radeon-city.py jogar "/caminho/para/o/jogo"
   ```

O kit procura o Proton nas instalações comuns do Steam. Para escolher uma instalação específica, defina `PROTONPATH` para a pasta que contém o executável `proton` antes de rodar os comandos.

```bash
export PROTONPATH="$HOME/.local/share/Steam/steamapps/common/Proton - Experimental"
```

## Perfil de referência da RX 7600

| Opção | Valor solicitado ao motor |
| --- | --- |
| Saída, escala e upscaler | 1920 × 1080, 77%, FSR 4 |
| Detalhe, pedestres e tráfego | 75%, 75%, 75% |
| Texturas, ray tracing e geração de quadros | Nível 0 (completas), RT por hardware e geração desligada |
| Limite de quadros | 30 FPS |
| Orçamento inicial de placa e streaming | 6.500 MiB e 2.800 MiB |
| Proteção de VRAM | Modo `cenas`, reserva de 85% e alvo de folga de 640 MiB |

O modo `cenas` pode reduzir temporariamente o orçamento de streaming sob pressão de memória. O limite real depende da memória reportada pelo driver. Confira o FSR e o ray tracing efetivamente carregados no log. FSR 4 sob Proton e RX 7600 depende das bibliotecas e do driver em uso.

Para comparar 512 e 640 MiB no mesmo motor, use `--folga-vram 512` na segunda execução pelo mesmo trecho. Mantenha o mesmo checkpoint, qualidade e condição de cache. Guarde o log de cada passagem antes de iniciar a seguinte. Compare a cutscene inteira, 30 segundos após recuperar o controle e um trajeto de 60 segundos em área densa. Registre o log de memória, o ponto da queda e os tempos por quadro quando disponíveis.

## Arquivos locais

| Caminho relativo ao kit | Conteúdo |
| --- | --- |
| `runtime/Sherex-AMD-2.5.28/` | Motor verificado, shaders AMD, bibliotecas FSR/SDL e licenças da release |
| `estado/saves/` | Saves e dados da execução Linux |
| `estado/cache/` | Cache do motor e log `last-run.log` |
| `estado/prefixo-proton/` | Prefixo exclusivo do Proton |

O importador usa somente os componentes listados e instala uma vez em pasta nova. O Direct3D 12 no Linux passa pelo vkd3d-proton sobre Vulkan. Os DLLs do Agility SDK para Windows ficam fora da instalação do kit. Para manter a opção de voltar, conserve o ZIP de origem e copie `estado/saves/` antes de migrar. Para experimentar outra cópia do kit, extraia-a em pasta própria.

## Validação e fontes

O ZIP oficial de 418.404.813 bytes foi importado neste ambiente Linux. O SHA-256 do ZIP e do `vodka.exe` informado abaixo foram conferidos. Os testes passaram com caminhos contendo espaços, isolamento de estado, recusa de sobrescrita, rejeição de arquivo adulterado e scripts alterados. A prévia e o encaminhamento de argumentos foram executados com umu, Proton e compilador simulados. A primeira inicialização real, a renderização, a estabilidade das cutscenes e os FPS aguardam teste no hardware.

| Arquivo verificado | SHA-256 |
| --- | --- |
| `Sherex-AMD-2.5.28-win64.zip` | `dcb5388e2999ce4a3df2cf6da3d2ab4a8e2029ad244e8b0a176092aec5370226` |
| `vodka.exe` | `61ef5c6e30f9d2af7a01acf39fc4961d544ff7d7fc387ae428dcd05f8193b0ad` |

Os scripts e o guia em `linux/` foram copiados sem alterações do commit upstream `e47c888e3fa22383bf712d5bb34e1b40d77ffdeb`. A licença acompanha o kit em `LICENSE-upstream`. [Scripts e guia Linux](https://github.com/lyrio4148-code/Sherex-AMD/tree/e47c888e3fa22383bf712d5bb34e1b40d77ffdeb/motor/linux) · [Release oficial 2.5.28](https://github.com/lyrio4148-code/Sherex-AMD/releases/tag/2.5.28) · [vkd3d-proton](https://github.com/HansKristian-Work/vkd3d-proton) · [Mesa RADV](https://docs.mesa3d.org/drivers/radv.html)
