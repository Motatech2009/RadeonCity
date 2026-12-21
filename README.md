# Radeon City

Launcher experimental para Windows x64 com perfis gráficos para AMD Radeon, desenvolvido com foco na RX 7600 de 8 GB. A meta de desempenho é 30 FPS renderizados, com Frame Gen desligado. O desempenho varia conforme a cena, o driver e a VRAM disponível.

## Downloads

- **Versão atual para Windows** · [Radeon City 0.7.3](https://github.com/Motatech2009/RadeonCity/releases/latest) · [Baixar ZIP](https://github.com/Motatech2009/RadeonCity/releases/download/v0.7.3/RadeonCity_0.7.3_Windows_RX7600.zip)
- **Linux experimental** · [Baixar kit para teste](https://github.com/Motatech2009/RadeonCity/releases/download/v0.7.3/RadeonCity_Linux_Experimental_Sherex_2.5.28.zip)
- **Prévia portátil para Windows** · [Radeon City 0.7.4](https://github.com/Motatech2009/RadeonCity/releases/tag/v0.7.4-portatil-teste) · montagem local com o ZIP oficial do Sherex AMD 2.4.28.
- **Série 0.7** · [0.7.2](https://github.com/Motatech2009/RadeonCity/releases/tag/v0.7.2) · [0.7.1](https://github.com/Motatech2009/RadeonCity/releases/tag/v0.7.1) · [0.7.0](https://github.com/Motatech2009/RadeonCity/releases/tag/v0.7.0)

- [Radeon City 0.6.0](https://github.com/Motatech2009/RadeonCity/releases/tag/v0.6.0) · [Baixar ZIP para Windows x64](https://github.com/Motatech2009/RadeonCity/releases/download/v0.6.0/RadeonCity_0.6.0_RX7600.zip)
- [Histórico 0.1.0, 0.1.1 e 0.2.0](https://github.com/Motatech2009/RadeonCity/releases/tag/historico-0.1-0.2)
- [Todos os releases publicados](https://github.com/Motatech2009/RadeonCity/releases)

## Instalação

No **Windows 0.7.3**, extraia o ZIP, abra `RadeonCity.exe` e clique em **Instalar runtimes** para baixar ou importar o ZIP oficial do Sherex AMD 2.5.28. Depois selecione a pasta do jogo.

No **Linux**, extraia o kit e siga o `LEIA-PRIMEIRO.md` para preparar a execução via Proton. A importação do runtime foi validada. O teste em jogo fica a cargo de quem instalar o kit.

### Versões anteriores

1. Escolha a versão e confira a base compatível na tabela.
2. Em [Releases](https://github.com/Motatech2009/RadeonCity/releases), baixe o ZIP correspondente quando o pacote estiver disponível. Extraia todo o conteúdo em uma pasta própria.
3. Abra `RadeonCity.exe` e selecione as pastas de uma instalação compatível do Sherex AMD ou do VODKA e do jogo que você já tem. Siga o `LEIA-ME.md` que acompanha o ZIP.
4. Na 0.6.0, escolha **Cidade · Meta de 30 FPS** para medir desempenho ou **Cidade · Texturas próximas** para priorizar o detalhe perto da câmera quando houver VRAM disponível.

## Histórico de versões

| Versão | Base compatível | Como funciona |
| --- | --- | --- |
| 0.7.4 experimental | Radeon City 0.6.1 com recursos da base 2.4.28 | Montagem portátil local com o ZIP oficial que o usuário já tem. |
| 0.7.3 | Sherex AMD 2.5.28 no modo oficial | Instalação direta dos runtimes na tela principal e importação de ZIP local. |
| 0.7.2 | Sherex AMD 2.5.28 no modo oficial | Benchmark de 60 segundos para trajetos e cutscenes. |
| 0.7.1 | Sherex AMD 2.5.28 no modo oficial | Catálogo de runtimes com verificação do pacote. |
| 0.7.0 | Sherex AMD 2.4.28 | Interface moderna e ajustes dos perfis gráficos. |
| 0.6.0 | Sherex AMD 2.4.28 | Interface com abas Jogar, Desempenho e Avançado. Os perfis de cidade usam 75% para detalhe, pedestres e tráfego, com Frame Gen desligado. O motor 0.6.1 evita oscilações do limite de streaming entre cortes curtos sob pressão de VRAM. |
| 0.5.9 | Sherex AMD 2.4.28 | Compara o caminho padrão AMD com a rotina específica da RX 7600, mantendo o motor 0.5.8. |
| 0.5.8 | Sherex AMD 2.4.28 | Ajusta a compactação para reduzir tentativas repetidas de realocar texturas sob pressão de VRAM. |
| 0.5.7 | Sherex AMD 2.4.28 | Usa o motor 0.5.6 e permite ligar ou desligar o alívio de VRAM para comparar as medições. |
| 0.5.6 | Sherex AMD 2.4.28 | Antecipa a liberação de alocações ociosas quando o uso de VRAM ultrapassa o orçamento do Windows. |
| 0.5.5 | Sherex AMD 2.4.28 | Versão de diagnóstico usada para capturar a queda de FPS e investigar o uso de VRAM. |
| 0.5.4 | Sherex AMD 2.4.28 | Recompila o motor sobre a base 2.4.28 e integra streaming da cidade, carga de pipelines e telemetria. |
| 0.5.3 | Sherex AMD 2.0.28 no motor próprio, 2.4.28 no modo oficial | Reusa o motor 0.5.2 e acrescenta alternativas FSR para comparar estabilidade com a cidade em 75%. |
| 0.5.2 | Sherex AMD 2.0.28 | Compara os perfis de cidade densa em 75% e 80%, variando distância de detalhe, pedestres e tráfego. |
| 0.5.1 | Sherex AMD 2.0.28 | Perfil Cidade densa voltado a trechos mais carregados. |
| 0.5.0 | Sherex AMD 2.0.28 | Motor compilado para a série 0.5 e perfis voltados à estabilidade na RX 7600. |
| 0.4.0 | VODKA 0.7.3 ou Sherex AMD 2.0.28 | Acrescenta o VODKA como base alternativa. |
| 0.3.5 | Sherex AMD 2.0.28 | Revisão do perfil de fidelidade com runtime no pacote. |
| 0.3.4 | Sherex AMD 2.0.28 | Perfis focados em fidelidade visual. |
| 0.3.3 | Sherex AMD 2.0.28 | Revisão do runtime da série 0.3 com ajustes de desempenho. |
| 0.3.2 | Sherex AMD 2.0.28 | Iteração experimental do runtime após a migração para a base 2.0.28. |
| 0.3.1 | Sherex AMD 2.0.28 | Migra para o Sherex baseado no VODKA 0.7.0. |
| 0.3.0 | Sherex AMD 1.16.28 | Experimenta distribuir a tradução das listas de comandos entre as threads do jogo e do runtime. |
| 0.2.0 | Sherex AMD 1.16.28 | Acrescenta perfil Personalizado e controle de geração de quadros. |
| 0.1.1 | Sherex AMD 1.16.28 | Revisão dos primeiros perfis para a RX 7600. |
| 0.1.0 | Sherex AMD 1.16.28 | Primeira versão do launcher, com foco em 30 FPS renderizados na cidade. |

O piso de 26 FPS da versão atual ainda precisa ser validado na prisão e no bar no mesmo checkpoint. Para comparar perfis, use a aba **Desempenho** e mantenha o mesmo trecho, a mesma resolução e a mesma configuração de Frame Gen.

Bases do projeto: [Sherex AMD](https://github.com/lyrio4148-code/Sherex-AMD) e [VODKA](https://github.com/skuza-oss/vodka).
