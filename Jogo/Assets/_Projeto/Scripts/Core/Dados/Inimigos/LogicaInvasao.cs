using System;
using UnityEngine;

namespace Jogo.Core
{
    /// <summary>As 4 fases do encontro da invasão (V2-04), em ordem estrita.</summary>
    public enum FaseInvasao
    {
        Inativa = 0,
        SalvasComAviso = 1,
        AtracagemEInvasao = 2,
        Chefe = 3,
        RecompensaESaque = 4,
        Encerrada = 5,
    }

    /// <summary>Motivo de encerramento da invasão (conclusão normal ou interrupção).</summary>
    public enum MotivoEncerramentoInvasao
    {
        Nenhum = 0,
        Concluida = 1,
        JogadoresDesmaiaram = 2,
        NavioDestruido = 3,
        Desistencia = 4,
    }

    /// <summary>
    /// Configuração da invasão dos esqueletos (V2-04).
    /// Valores não definidos no Plano-evolucao.md ou GDD.md estão marcados como PROPOSTA.
    /// </summary>
    [Serializable]
    public struct ConfigInvasao
    {
        public const int LimiteMinimoAtivos = 1;
        public const int LimitePlanoMinAtivos = 3;
        public const int LimitePlanoMaxAtivos = 4;

        public int salvasNecessarias;         // Plano V2-04: 2-3 salvas de canhao com aviso
        public float tempoAvisoSalva;         // GDD 11.2 / NavioPirataDefinicao: 2.0 s
        public float intervaloEntreSalvas;    // PROPOSTA (nao especificado no plano/GDD)
        public bool gerenciarRitmoSalvas;     // PROPOSTA (true = timer interno conduz salvas; false = CanhaoPirata chama RegistrarSalvaConcluida)

        public int totalEsqueletos;           // PROPOSTA (nao especificado no plano/GDD)
        public int maximoEsqueletosAtivos;    // Plano V2-04: 3-4 esqueletos ativos no maximo
        public float intervaloEntreSpawns;    // PROPOSTA (nao especificado no plano/GDD)

        public float tempoAvisoChefe;         // PROPOSTA (nao especificado no plano/GDD)
        public float tempoMaximoSaque;        // GDD 11.1 / ConfigNavio.tempoRendidoMaximo: 240 s
        public float dtMaximoPorPasso;        // PROPOSTA (protecao contra lag extremo)

        public static ConfigInvasao Padrao => new ConfigInvasao
        {
            salvasNecessarias = 3,
            tempoAvisoSalva = 2.0f,
            intervaloEntreSalvas = 3.5f,
            gerenciarRitmoSalvas = true,
            totalEsqueletos = 6,
            maximoEsqueletosAtivos = 4,
            intervaloEntreSpawns = 1.25f,
            tempoAvisoChefe = 2.0f,
            tempoMaximoSaque = 240f,
            dtMaximoPorPasso = 1.0f,
        };
    }

    /// <summary>Entradas por quadro vindas da cena para <see cref="LogicaInvasao.Avancar"/> (0 alocação).</summary>
    public struct EntradasInvasao
    {
        public bool navioAtracado;
        public bool todosJogadoresCaidos;
        public bool navioDestruido;
        public bool jogadorDesistiu;
        public bool saqueCompletoExterno;
    }

    /// <summary>Eventos e estado instantâneo emitidos por <see cref="LogicaInvasao.Avancar"/> (0 alocação).</summary>
    public struct ResultadoPassoInvasao
    {
        public FaseInvasao faseAnterior;
        public FaseInvasao faseAtual;
        public MotivoEncerramentoInvasao motivoEncerramento;
        public bool mudouFase;

        // Fase 1: Salvas com aviso
        public bool iniciouAvisoSalva;
        public bool salvaEmAviso;
        public float progressoAvisoSalva;
        public bool disparouSalva;
        public int salvasConcluidas;

        // Fase 2: Atracagem e invasao
        public bool pranchaEstendida;
        public int spawnsSolicitados;
        public int esqueletosAtivos;
        public int esqueletosNaFila;
        public int esqueletosDerrotados;

        // Fase 3: Chefe
        public bool iniciouAvisoChefe;
        public bool avisoChefeAtivo;
        public float progressoAvisoChefe;
        public bool invocarChefe;
        public bool barraChefeVisivel;

        // Fase 4: Recompensa e saque
        public bool entregarRecompensa;
        public bool podeSaquear;
        public float tempoSaqueRestante;

        // Encerramento
        public bool limparPool;
        public bool navioPodeIrEmbora;
    }

    /// <summary>Snapshot serializável da invasão para guardar e restaurar o encontro.</summary>
    [Serializable]
    public struct DadosInvasao
    {
        public FaseInvasao fase;
        public MotivoEncerramentoInvasao motivoEncerramento;
        public int salvasConcluidas;
        public bool salvaEmAviso;
        public float tempoSubfaseSalva;
        public bool navioAtracado;
        public int totalEsqueletos;
        public int maximoEsqueletosAtivos;
        public int esqueletosAtivos;
        public int esqueletosNaFila;
        public int esqueletosDerrotados;
        public float relogioSpawn;
        public bool chefeInvocado;
        public bool chefeDerrotado;
        public float tempoAvisoChefeRestante;
        public bool recompensaJaEntregue;
        public bool saqueCompleto;
        public float tempoSaqueRestante;
        public bool poolLimpo;
    }

    /// <summary>
    /// Máquina de estados pura das 4 fases da invasão pirata T3 (V2-04):
    /// 1) Salvas com aviso -> 2) Atracagem e invasão (máx 3-4 esqueletos ativos, resto espera vaga) ->
    /// 3) Chefe (somente após o último esqueleto cair) -> 4) Recompensa (1x) e saque antes de ir embora.
    /// Qualquer fase pode ser interrompida sem travar nem duplicar recompensa; 0 alocação por quadro.
    /// </summary>
    public struct LogicaInvasao
    {
        private FaseInvasao fase;
        private MotivoEncerramentoInvasao motivoEncerramento;

        private int salvasConcluidas;
        private bool salvaEmAviso;
        private float tempoSubfaseSalva;

        private bool navioAtracado;
        private int totalEsqueletos;
        private int maximoEsqueletosAtivos;
        private int esqueletosAtivos;
        private int esqueletosNaFila;
        private int esqueletosDerrotados;
        private float relogioSpawn;

        private bool chefeInvocado;
        private bool chefeDerrotado;
        private float tempoAvisoChefeRestante;
        private bool inicioAvisoChefePendenteEmissao;
        private bool invocarChefePendenteEmissao;

        private bool recompensaJaEntregue;
        private bool recompensaPendenteEmissao;
        private bool saqueCompleto;
        private float tempoSaqueRestante;
        private bool poolLimpo;
        private bool limpezaPendenteEmissao;

        public FaseInvasao Fase => fase;
        public MotivoEncerramentoInvasao MotivoEncerramento => motivoEncerramento;
        public int SalvasConcluidas => salvasConcluidas;
        public bool SalvaEmAviso => salvaEmAviso;
        public bool NavioAtracado => navioAtracado;
        public int TotalEsqueletos => totalEsqueletos;
        public int MaximoEsqueletosAtivos => maximoEsqueletosAtivos;
        public int EsqueletosAtivos => esqueletosAtivos;
        public int EsqueletosNaFila => esqueletosNaFila;
        public int EsqueletosDerrotados => esqueletosDerrotados;
        public bool ChefeInvocado => chefeInvocado;
        public bool ChefeDerrotado => chefeDerrotado;
        public bool RecompensaJaEntregue => recompensaJaEntregue;
        public bool SaqueCompleto => saqueCompleto;
        public float TempoSaqueRestante => tempoSaqueRestante;
        public bool PoolLimpo => poolLimpo;
        public bool Encerrada => fase == FaseInvasao.Encerrada;
        public bool PranchaEstendida =>
            (fase == FaseInvasao.AtracagemEInvasao && navioAtracado)
            || fase == FaseInvasao.Chefe
            || fase == FaseInvasao.RecompensaESaque;

        /// <summary>Inicia um novo encontro na Fase 1 (<see cref="FaseInvasao.SalvasComAviso"/>).</summary>
        public void Iniciar(in ConfigInvasao config)
        {
            ConfigInvasao c = SanitizarConfig(in config);
            fase = FaseInvasao.SalvasComAviso;
            motivoEncerramento = MotivoEncerramentoInvasao.Nenhum;

            salvasConcluidas = 0;
            salvaEmAviso = false;
            tempoSubfaseSalva = 0f;

            navioAtracado = false;
            totalEsqueletos = c.totalEsqueletos;
            maximoEsqueletosAtivos = c.maximoEsqueletosAtivos;
            esqueletosAtivos = 0;
            esqueletosNaFila = c.totalEsqueletos;
            esqueletosDerrotados = 0;
            relogioSpawn = 0f;

            chefeInvocado = false;
            chefeDerrotado = false;
            tempoAvisoChefeRestante = c.tempoAvisoChefe;
            inicioAvisoChefePendenteEmissao = false;
            invocarChefePendenteEmissao = false;

            recompensaJaEntregue = false;
            recompensaPendenteEmissao = false;
            saqueCompleto = false;
            tempoSaqueRestante = c.tempoMaximoSaque;
            poolLimpo = false;
            limpezaPendenteEmissao = false;
        }

        /// <summary>
        /// Registra uma salva concluída pelos canhões externos (só aceita na Fase 1).
        /// Retorna true se aceitou e contou a salva.
        /// </summary>
        public bool RegistrarSalvaConcluida(in ConfigInvasao config)
        {
            if (fase != FaseInvasao.SalvasComAviso) return false;
            ConfigInvasao c = SanitizarConfig(in config);
            salvasConcluidas++;
            salvaEmAviso = false;
            tempoSubfaseSalva = 0f;
            if (salvasConcluidas >= c.salvasNecessarias)
                EntrarFaseAtracagem();
            return true;
        }

        /// <summary>Marca que o navio terminou de atracar e estendeu a prancha (só na Fase 2).</summary>
        public bool RegistrarAtracagem()
        {
            if (fase != FaseInvasao.AtracagemEInvasao) return false;
            navioAtracado = true;
            return true;
        }

        /// <summary>
        /// Registra que 1 esqueleto ativo caiu (só na Fase 2).
        /// Libera vaga para o próximo da fila ou avança ao Chefe após o último cair.
        /// </summary>
        public bool RegistrarMorteEsqueleto(in ConfigInvasao config)
        {
            if (fase != FaseInvasao.AtracagemEInvasao || esqueletosAtivos <= 0) return false;
            ConfigInvasao c = SanitizarConfig(in config);
            esqueletosAtivos--;
            esqueletosDerrotados++;

            if (esqueletosAtivos == 0 && esqueletosNaFila == 0 && esqueletosDerrotados >= totalEsqueletos)
                EntrarFaseChefe(in c);

            return true;
        }

        /// <summary>Devolve 1 vaga para a fila caso o pool não tenha conseguido spawnar um esqueleto.</summary>
        public bool DevolverVagaEsqueleto()
        {
            if (fase != FaseInvasao.AtracagemEInvasao || esqueletosAtivos <= 0) return false;
            esqueletosAtivos--;
            esqueletosNaFila++;
            return true;
        }

        /// <summary>Registra a derrota do Pirata-Chefe (só na Fase 3, após o chefe ter entrado).</summary>
        public bool RegistrarMorteChefe(in ConfigInvasao config)
        {
            if (fase != FaseInvasao.Chefe || !chefeInvocado || chefeDerrotado) return false;
            ConfigInvasao c = SanitizarConfig(in config);
            chefeDerrotado = true;
            EntrarFaseRecompensaESaque(in c);
            return true;
        }

        /// <summary>Registra que todos os baús/containers do saque foram coletados (só na Fase 4).</summary>
        public bool RegistrarSaqueCompleto()
        {
            if (fase != FaseInvasao.RecompensaESaque || saqueCompleto) return false;
            saqueCompleto = true;
            EncerrarInterno(MotivoEncerramentoInvasao.Concluida);
            return true;
        }

        /// <summary>
        /// Interrompe a invasão em qualquer fase ativa (jogador desmaiou, navio destruído ou desistência).
        /// Idempotente: nunca trava nem entrega recompensa em dobro.
        /// </summary>
        public bool Interromper(MotivoEncerramentoInvasao motivo)
        {
            if (fase == FaseInvasao.Inativa || fase == FaseInvasao.Encerrada) return false;
            if (motivo == MotivoEncerramentoInvasao.Nenhum || motivo == MotivoEncerramentoInvasao.Concluida)
                motivo = MotivoEncerramentoInvasao.Desistencia;

            EncerrarInterno(motivo);
            return true;
        }

        /// <summary>Exporta todo o estado da invasão sem alocar memória.</summary>
        public void ExportarEstado(ref DadosInvasao destino)
        {
            destino.fase = fase;
            destino.motivoEncerramento = motivoEncerramento;
            destino.salvasConcluidas = salvasConcluidas;
            destino.salvaEmAviso = salvaEmAviso;
            destino.tempoSubfaseSalva = tempoSubfaseSalva;
            destino.navioAtracado = navioAtracado;
            destino.totalEsqueletos = totalEsqueletos;
            destino.maximoEsqueletosAtivos = maximoEsqueletosAtivos;
            destino.esqueletosAtivos = esqueletosAtivos;
            destino.esqueletosNaFila = esqueletosNaFila;
            destino.esqueletosDerrotados = esqueletosDerrotados;
            destino.relogioSpawn = relogioSpawn;
            destino.chefeInvocado = chefeInvocado;
            destino.chefeDerrotado = chefeDerrotado;
            destino.tempoAvisoChefeRestante = tempoAvisoChefeRestante;
            destino.recompensaJaEntregue = recompensaJaEntregue;
            destino.saqueCompleto = saqueCompleto;
            destino.tempoSaqueRestante = tempoSaqueRestante;
            destino.poolLimpo = poolLimpo;
        }

        /// <summary>Restaura estado salvo, sanitizando contadores e preservando a trava anti-recompensa-dupla.</summary>
        public void RestaurarEstado(in DadosInvasao dados, in ConfigInvasao config)
        {
            ConfigInvasao c = SanitizarConfig(in config);

            fase = dados.fase >= FaseInvasao.Inativa && dados.fase <= FaseInvasao.Encerrada
                ? dados.fase
                : FaseInvasao.Inativa;
            motivoEncerramento = dados.motivoEncerramento >= MotivoEncerramentoInvasao.Nenhum
                && dados.motivoEncerramento <= MotivoEncerramentoInvasao.Desistencia
                ? dados.motivoEncerramento
                : MotivoEncerramentoInvasao.Nenhum;

            salvasConcluidas = Mathf.Max(0, dados.salvasConcluidas);
            salvaEmAviso = dados.salvaEmAviso;
            tempoSubfaseSalva = SanitizarNaoNegativo(dados.tempoSubfaseSalva);
            navioAtracado = dados.navioAtracado;

            totalEsqueletos = dados.totalEsqueletos > 0 ? dados.totalEsqueletos : c.totalEsqueletos;
            int maxPermitido = ClampMaximoAtivos(dados.maximoEsqueletosAtivos > 0 ? dados.maximoEsqueletosAtivos : c.maximoEsqueletosAtivos);
            maximoEsqueletosAtivos = maxPermitido;

            esqueletosDerrotados = Mathf.Clamp(dados.esqueletosDerrotados, 0, totalEsqueletos);
            int restantes = totalEsqueletos - esqueletosDerrotados;
            esqueletosAtivos = Mathf.Clamp(dados.esqueletosAtivos, 0, Mathf.Min(restantes, maximoEsqueletosAtivos));
            esqueletosNaFila = restantes - esqueletosAtivos;
            relogioSpawn = SanitizarNaoNegativo(dados.relogioSpawn);

            chefeInvocado = dados.chefeInvocado;
            chefeDerrotado = dados.chefeDerrotado;
            tempoAvisoChefeRestante = SanitizarNaoNegativo(dados.tempoAvisoChefeRestante);
            inicioAvisoChefePendenteEmissao = false;
            invocarChefePendenteEmissao = false;

            recompensaJaEntregue = dados.recompensaJaEntregue;
            recompensaPendenteEmissao = false;
            saqueCompleto = dados.saqueCompleto;
            tempoSaqueRestante = float.IsNaN(dados.tempoSaqueRestante) || float.IsInfinity(dados.tempoSaqueRestante)
                ? c.tempoMaximoSaque
                : Mathf.Clamp(dados.tempoSaqueRestante, 0f, c.tempoMaximoSaque);
            poolLimpo = dados.poolLimpo;
            limpezaPendenteEmissao = false;

            // Garante coerência se o estado salvo estiver inconsistente com as regras da fase.
            if (fase == FaseInvasao.Chefe && !chefeInvocado && tempoAvisoChefeRestante > c.tempoAvisoChefe)
                tempoAvisoChefeRestante = c.tempoAvisoChefe;

            if (fase == FaseInvasao.RecompensaESaque)
                recompensaJaEntregue = true; // se já estava nesta fase no save, recompensa já foi dada antes de salvar
        }

        /// <summary>
        /// Após carregar um save, devolve à fila os esqueletos que estavam ativos antes de fechar o app
        /// e que ainda precisam ser recolocados do pool na cena.
        /// </summary>
        public void ReconciliarAtivosAposLoad(int ativosJaPresentesNaCena)
        {
            if (fase != FaseInvasao.AtracagemEInvasao) return;
            int presentes = Mathf.Clamp(ativosJaPresentesNaCena, 0, esqueletosAtivos);
            int faltando = esqueletosAtivos - presentes;
            if (faltando <= 0) return;
            esqueletosAtivos = presentes;
            esqueletosNaFila += faltando;
            relogioSpawn = 0f;
        }

        /// <summary>
        /// Avança a invasão por <paramref name="dt"/> segundos sem alocar memória.
        /// Seguro para dt zero, negativo, NaN, infinito ou grande; consistente entre 30 e 60 fps.
        /// </summary>
        public ResultadoPassoInvasao Avancar(float dt, in EntradasInvasao entradas, in ConfigInvasao config)
        {
            ConfigInvasao c = SanitizarConfig(in config);
            var resultado = new ResultadoPassoInvasao
            {
                faseAnterior = fase,
                faseAtual = fase,
                motivoEncerramento = motivoEncerramento,
                salvasConcluidas = salvasConcluidas,
                salvaEmAviso = salvaEmAviso,
                progressoAvisoSalva = ProgressoAvisoSalva(in c),
                pranchaEstendida = PranchaEstendida,
                esqueletosAtivos = esqueletosAtivos,
                esqueletosNaFila = esqueletosNaFila,
                esqueletosDerrotados = esqueletosDerrotados,
                avisoChefeAtivo = fase == FaseInvasao.Chefe && !chefeInvocado,
                progressoAvisoChefe = ProgressoAvisoChefe(in c),
                barraChefeVisivel = fase == FaseInvasao.Chefe && chefeInvocado && !chefeDerrotado,
                podeSaquear = fase == FaseInvasao.RecompensaESaque,
                tempoSaqueRestante = tempoSaqueRestante,
                navioPodeIrEmbora = fase == FaseInvasao.Encerrada,
            };

            if (fase == FaseInvasao.Inativa)
                return resultado;

            if (fase == FaseInvasao.Encerrada)
            {
                if (limpezaPendenteEmissao)
                {
                    resultado.limparPool = true;
                    limpezaPendenteEmissao = false;
                }
                resultado.navioPodeIrEmbora = true;
                return resultado;
            }

            // 1. Interrupções têm prioridade absoluta em qualquer fase ativa.
            if (entradas.todosJogadoresCaidos)
            {
                EncerrarInterno(MotivoEncerramentoInvasao.JogadoresDesmaiaram);
                FinalizarSaida(ref resultado, in c);
                return resultado;
            }
            if (entradas.navioDestruido)
            {
                EncerrarInterno(MotivoEncerramentoInvasao.NavioDestruido);
                FinalizarSaida(ref resultado, in c);
                return resultado;
            }
            if (entradas.jogadorDesistiu)
            {
                EncerrarInterno(MotivoEncerramentoInvasao.Desistencia);
                FinalizarSaida(ref resultado, in c);
                return resultado;
            }

            // Emite recompensa pendente (ex.: entrou na fase 4 por chamada direta de RegistrarMorteChefe).
            if (recompensaPendenteEmissao)
            {
                resultado.entregarRecompensa = true;
                recompensaPendenteEmissao = false;
            }

            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
            {
                FinalizarSaida(ref resultado, in c);
                return resultado;
            }

            // 2. Processa somente a fase atual — nunca pula duas fases numa mesma atualização.
            switch (fase)
            {
                case FaseInvasao.SalvasComAviso:
                    AtualizarFaseSalvas(dt, in c, ref resultado);
                    break;

                case FaseInvasao.AtracagemEInvasao:
                    AtualizarFaseAtracagemEInvasao(dt, in entradas, in c, ref resultado);
                    break;

                case FaseInvasao.Chefe:
                    AtualizarFaseChefe(dt, in c, ref resultado);
                    break;

                case FaseInvasao.RecompensaESaque:
                    AtualizarFaseRecompensaESaque(dt, in entradas, ref resultado);
                    break;
            }

            FinalizarSaida(ref resultado, in c);
            return resultado;
        }

        private void AtualizarFaseSalvas(float dt, in ConfigInvasao c, ref ResultadoPassoInvasao resultado)
        {
            if (salvasConcluidas >= c.salvasNecessarias)
            {
                EntrarFaseAtracagem();
                return;
            }

            if (!c.gerenciarRitmoSalvas) return;

            float restante = Mathf.Min(dt, c.dtMaximoPorPasso);
            tempoSubfaseSalva += restante;

            if (!salvaEmAviso)
            {
                if (tempoSubfaseSalva < c.intervaloEntreSalvas) return;

                float excesso = tempoSubfaseSalva - c.intervaloEntreSalvas;
                salvaEmAviso = true;
                tempoSubfaseSalva = excesso;
                resultado.iniciouAvisoSalva = true;
            }

            if (salvaEmAviso && tempoSubfaseSalva >= c.tempoAvisoSalva)
            {
                float excesso = tempoSubfaseSalva - c.tempoAvisoSalva;
                salvaEmAviso = false;
                salvasConcluidas++;
                resultado.disparouSalva = true;

                if (salvasConcluidas >= c.salvasNecessarias)
                {
                    tempoSubfaseSalva = 0f;
                    EntrarFaseAtracagem();
                }
                else
                {
                    tempoSubfaseSalva = Mathf.Min(excesso, c.intervaloEntreSalvas * 0.99f);
                }
            }
        }

        private void AtualizarFaseAtracagemEInvasao(
            float dt,
            in EntradasInvasao entradas,
            in ConfigInvasao c,
            ref ResultadoPassoInvasao resultado)
        {
            if (entradas.navioAtracado)
                navioAtracado = true;

            if (!navioAtracado)
                return;

            // Se todos os esqueletos da onda já caíram, libera entrada do Chefe.
            if (esqueletosAtivos == 0 && esqueletosNaFila == 0 && esqueletosDerrotados >= totalEsqueletos)
            {
                EntrarFaseChefe(in c);
                return;
            }

            if (esqueletosNaFila <= 0 || esqueletosAtivos >= maximoEsqueletosAtivos)
                return;

            if (c.intervaloEntreSpawns <= 0f)
            {
                int vagas = maximoEsqueletosAtivos - esqueletosAtivos;
                int qtd = vagas < esqueletosNaFila ? vagas : esqueletosNaFila;
                esqueletosAtivos += qtd;
                esqueletosNaFila -= qtd;
                resultado.spawnsSolicitados = qtd;
                return;
            }

            relogioSpawn -= Mathf.Min(dt, c.dtMaximoPorPasso);
            if (relogioSpawn <= 0f)
            {
                float excesso = -relogioSpawn;
                esqueletosAtivos++;
                esqueletosNaFila--;
                resultado.spawnsSolicitados = 1;
                relogioSpawn = Mathf.Max(0f, c.intervaloEntreSpawns - Mathf.Min(excesso, c.intervaloEntreSpawns));
            }
        }

        private void AtualizarFaseChefe(float dt, in ConfigInvasao c, ref ResultadoPassoInvasao resultado)
        {
            if (chefeInvocado) return;

            tempoAvisoChefeRestante -= dt;
            if (tempoAvisoChefeRestante <= 0f)
            {
                tempoAvisoChefeRestante = 0f;
                chefeInvocado = true;
                resultado.invocarChefe = true;
            }
        }

        private void AtualizarFaseRecompensaESaque(
            float dt,
            in EntradasInvasao entradas,
            ref ResultadoPassoInvasao resultado)
        {
            if (entradas.saqueCompletoExterno)
            {
                saqueCompleto = true;
                EncerrarInterno(MotivoEncerramentoInvasao.Concluida);
                return;
            }

            tempoSaqueRestante -= dt;
            if (tempoSaqueRestante <= 0f)
            {
                tempoSaqueRestante = 0f;
                EncerrarInterno(MotivoEncerramentoInvasao.Concluida);
            }
        }

        private void EntrarFaseAtracagem()
        {
            fase = FaseInvasao.AtracagemEInvasao;
            salvaEmAviso = false;
            tempoSubfaseSalva = 0f;
            relogioSpawn = 0f; // 1º esqueleto entra assim que o navio atracar
        }

        private void EntrarFaseChefe(in ConfigInvasao c)
        {
            fase = FaseInvasao.Chefe;
            tempoAvisoChefeRestante = c.tempoAvisoChefe;
            chefeInvocado = tempoAvisoChefeRestante <= 0f;
            inicioAvisoChefePendenteEmissao = !chefeInvocado;
            invocarChefePendenteEmissao = chefeInvocado;
        }

        private void EntrarFaseRecompensaESaque(in ConfigInvasao c)
        {
            fase = FaseInvasao.RecompensaESaque;
            tempoSaqueRestante = c.tempoMaximoSaque;
            if (!recompensaJaEntregue)
            {
                recompensaJaEntregue = true;
                recompensaPendenteEmissao = true;
            }
        }

        private void EncerrarInterno(MotivoEncerramentoInvasao motivo)
        {
            fase = FaseInvasao.Encerrada;
            motivoEncerramento = motivo;
            salvaEmAviso = false;
            recompensaPendenteEmissao = false;
            inicioAvisoChefePendenteEmissao = false;
            invocarChefePendenteEmissao = false;
            if (!poolLimpo)
            {
                poolLimpo = true;
                limpezaPendenteEmissao = true;
            }
        }

        private void FinalizarSaida(ref ResultadoPassoInvasao resultado, in ConfigInvasao c)
        {
            if (recompensaPendenteEmissao)
            {
                resultado.entregarRecompensa = true;
                recompensaPendenteEmissao = false;
            }
            if (inicioAvisoChefePendenteEmissao)
            {
                resultado.iniciouAvisoChefe = true;
                inicioAvisoChefePendenteEmissao = false;
            }
            if (invocarChefePendenteEmissao)
            {
                resultado.invocarChefe = true;
                invocarChefePendenteEmissao = false;
            }
            if (limpezaPendenteEmissao)
            {
                resultado.limparPool = true;
                limpezaPendenteEmissao = false;
            }

            resultado.faseAtual = fase;
            resultado.motivoEncerramento = motivoEncerramento;
            resultado.mudouFase = resultado.faseAnterior != fase;
            resultado.salvasConcluidas = salvasConcluidas;
            resultado.salvaEmAviso = salvaEmAviso;
            resultado.progressoAvisoSalva = ProgressoAvisoSalva(in c);
            resultado.pranchaEstendida = PranchaEstendida;
            resultado.esqueletosAtivos = esqueletosAtivos;
            resultado.esqueletosNaFila = esqueletosNaFila;
            resultado.esqueletosDerrotados = esqueletosDerrotados;
            resultado.avisoChefeAtivo = fase == FaseInvasao.Chefe && !chefeInvocado;
            resultado.progressoAvisoChefe = ProgressoAvisoChefe(in c);
            resultado.barraChefeVisivel = fase == FaseInvasao.Chefe && chefeInvocado && !chefeDerrotado;
            resultado.podeSaquear = fase == FaseInvasao.RecompensaESaque;
            resultado.tempoSaqueRestante = tempoSaqueRestante;
            resultado.navioPodeIrEmbora = fase == FaseInvasao.Encerrada;
        }

        private float ProgressoAvisoSalva(in ConfigInvasao c)
        {
            if (fase != FaseInvasao.SalvasComAviso || !salvaEmAviso) return 0f;
            return Mathf.Clamp01(tempoSubfaseSalva / c.tempoAvisoSalva);
        }

        private float ProgressoAvisoChefe(in ConfigInvasao c)
        {
            if (fase != FaseInvasao.Chefe || chefeInvocado || c.tempoAvisoChefe <= 0f) return 0f;
            return Mathf.Clamp01(1f - tempoAvisoChefeRestante / c.tempoAvisoChefe);
        }

        private static ConfigInvasao SanitizarConfig(in ConfigInvasao c)
        {
            ConfigInvasao s = c;
            s.salvasNecessarias = c.salvasNecessarias < 1 ? 1 : c.salvasNecessarias;
            s.tempoAvisoSalva = SanitizarPositivo(c.tempoAvisoSalva, 2.0f);
            s.intervaloEntreSalvas = SanitizarNaoNegativo(c.intervaloEntreSalvas);
            s.totalEsqueletos = c.totalEsqueletos < 1 ? 1 : c.totalEsqueletos;
            s.maximoEsqueletosAtivos = ClampMaximoAtivos(c.maximoEsqueletosAtivos);
            s.intervaloEntreSpawns = SanitizarNaoNegativo(c.intervaloEntreSpawns);
            s.tempoAvisoChefe = SanitizarNaoNegativo(c.tempoAvisoChefe);
            s.tempoMaximoSaque = SanitizarPositivo(c.tempoMaximoSaque, 240f);
            s.dtMaximoPorPasso = SanitizarPositivo(c.dtMaximoPorPasso, 1.0f);
            return s;
        }

        private static int ClampMaximoAtivos(int valor)
        {
            if (valor < ConfigInvasao.LimiteMinimoAtivos) return ConfigInvasao.LimiteMinimoAtivos;
            if (valor > ConfigInvasao.LimitePlanoMaxAtivos) return ConfigInvasao.LimitePlanoMaxAtivos;
            return valor;
        }

        private static float SanitizarPositivo(float valor, float padrao) =>
            float.IsNaN(valor) || float.IsInfinity(valor) || valor <= 0f ? padrao : valor;

        private static float SanitizarNaoNegativo(float valor) =>
            float.IsNaN(valor) || float.IsInfinity(valor) || valor < 0f ? 0f : valor;
    }
}
