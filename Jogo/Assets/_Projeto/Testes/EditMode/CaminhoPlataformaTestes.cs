using System;
using System.Collections.Generic;
using System.Diagnostics;
using Jogo.Core;
using Jogo.Qualidade;
using NUnit.Framework;

namespace Jogo.Testes
{
    public sealed class CaminhoPlataformaTestes
    {
        private MapaConstrucao mapa;
        private LogicaCaminhoPlataforma busca;
        private List<CelulaAndar> caminho;

        [SetUp]
        public void Preparar()
        {
            mapa = new MapaConstrucao(new DadosJangada());
            busca = new LogicaCaminhoPlataforma();
            caminho = new List<CelulaAndar>(64);
        }

        private void Fundacao(int x, int z)
        {
            mapa.Dados.celulas.Add(new CelulaJangada(x, z, "fundacao"));
            mapa.AvisarFundacao(x, z, true);
        }

        private void RetanguloFundacao(int minX, int maxX, int minZ, int maxZ)
        {
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    Fundacao(x, z);
        }

        private PecaConstruida Por(string tipo, int x = 0, int a = 0, int z = 0, int lado = 0, int giro = 0)
        {
            var lugar = new LugarPeca(tipo, x, a, z, lado, giro);
            Assert.That(LogicaConstrucao3D.Validar(mapa, lugar), Is.EqualTo(MotivoConstrucao.Pode),
                "Peça inválida no teste: " + tipo + " (" + x + ", " + a + ", " + z + ", lado=" + lado + ", giro=" + giro + ")");
            return mapa.Adicionar(lugar);
        }

        private void Estacao(int x, int a, int z, string tipo = "grelha")
        {
            Assert.That(LogicaConstrucao3D.ValidarEstacao(mapa, x, a, z), Is.EqualTo(MotivoConstrucao.Pode),
                "Estação inválida no teste: (" + x + ", " + a + ", " + z + ")");
            mapa.Dados.estacoes.Add(new DadosEstacao(x, z, tipo) { andar = a });
            mapa.AvisarEstacao(x, a, z, true);
        }

        [Test]
        public void CaminhoEmLinhaRetaSemObstaculos()
        {
            RetanguloFundacao(0, 4, 0, 0);

            ResultadoCaminhoPlataforma res = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(4, 0, 0),
                caminho);

            Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(res.TemCaminho, Is.True);
            Assert.That(res.Livre, Is.True);
            Assert.That(res.passos, Is.EqualTo(4));
            Assert.That(res.totalObstaculos, Is.Zero);
            Assert.That(res.primeiroObstaculo.tipo, Is.EqualTo(TipoObstaculoCaminho.Nenhum));
            Assert.That(caminho.Count, Is.EqualTo(5));
            for (int i = 0; i <= 4; i++)
                Assert.That(caminho[i], Is.EqualTo(new CelulaAndar(i, 0, 0)));
        }

        [Test]
        public void DesviaDeParedesSemDestruirQuandoHaRotaLivre()
        {
            RetanguloFundacao(0, 2, 0, 2);
            // Fecha a linha reta no centro (z=1) entre x=0..1 e x=1..2 com paredes no meio.
            Por(TiposPeca.Parede, 1, 0, 0, lado: 0); // entre (1,0) e (1,1)
            Por(TiposPeca.Parede, 0, 0, 1, lado: 1); // entre (0,1) e (1,1)
            Por(TiposPeca.Parede, 1, 0, 1, lado: 1); // entre (1,1) e (2,1)

            ResultadoCaminhoPlataforma res = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 1),
                new CelulaAndar(2, 0, 1),
                caminho);

            Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(res.totalObstaculos, Is.Zero);
            // Deve dar a volta por z=2 (ou z=0 se estivesse livre; z=0 tem parede entre (1,0) e (1,1), mas z=0 continua livre horizontalmente!).
            // De (0,1)->(0,0)->(1,0)->(2,0)->(2,1) tem 4 passos.
            Assert.That(res.passos, Is.EqualTo(4));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(0, 0, 1)));
            Assert.That(caminho[caminho.Count - 1], Is.EqualTo(new CelulaAndar(2, 0, 1)));
        }

        [Test]
        public void FuncionaComCoordenadasNegativas()
        {
            RetanguloFundacao(-12, -9, -8, -5);
            Por(TiposPeca.Parede, -11, 0, -7, lado: 1);
            Por(TiposPeca.Parede, -11, 0, -6, lado: 1);

            ResultadoCaminhoPlataforma res = busca.Calcular(
                mapa,
                new CelulaAndar(-12, 0, -7),
                new CelulaAndar(-9, 0, -7),
                caminho);

            Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(res.passos, Is.EqualTo(5));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(-12, 0, -7)));
            Assert.That(caminho[caminho.Count - 1], Is.EqualTo(new CelulaAndar(-9, 0, -7)));
            for (int i = 0; i < caminho.Count; i++)
            {
                Assert.That(caminho[i].x, Is.InRange(-12, -9));
                Assert.That(caminho[i].z, Is.InRange(-8, -5));
            }
        }

        [Test]
        public void PortaFechadaBloqueiaEPortaAbertaLiberaAtualizandoVersao()
        {
            RetanguloFundacao(0, 2, 0, 0);
            PecaConstruida porta = Por(TiposPeca.Porta, 0, 0, 0, lado: 1);

            ResultadoCaminhoPlataforma fechado = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(2, 0, 0),
                caminho);

            Assert.That(fechado.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(fechado.totalObstaculos, Is.EqualTo(1));
            Assert.That(fechado.primeiroObstaculo.tipo, Is.EqualTo(TipoObstaculoCaminho.Peca));
            Assert.That(fechado.primeiroObstaculo.idPeca, Is.EqualTo(porta.id));
            Assert.That(fechado.primeiroObstaculo.celulaAntes, Is.EqualTo(new CelulaAndar(0, 0, 0)));
            Assert.That(caminho.Count, Is.EqualTo(1));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(0, 0, 0)));
            Assert.That(busca.MapaMudou(mapa), Is.False);

            // Abre a porta sem reconstruir o mapa: a versão do mapa deve detectar a mudança.
            porta.aberta = true;
            Assert.That(busca.MapaMudou(mapa), Is.True);

            ResultadoCaminhoPlataforma aberto = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(2, 0, 0),
                caminho);

            Assert.That(aberto.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(aberto.passos, Is.EqualTo(2));
            Assert.That(caminho.Count, Is.EqualTo(3));

            // Fecha de novo: volta a bloquear.
            porta.aberta = false;
            ResultadoCaminhoPlataforma fechouDeNovo = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(2, 0, 0),
                caminho);
            Assert.That(fechouDeNovo.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(fechouDeNovo.primeiroObstaculo.idPeca, Is.EqualTo(porta.id));
        }

        [TestCase(TiposPeca.Parede)]
        [TestCase(TiposPeca.Janela)]
        [TestCase(TiposPeca.MeiaParede)]
        [TestCase(TiposPeca.Cerca)]
        public void TodasAsBordasSolidasBloqueiam(string tipoBorda)
        {
            RetanguloFundacao(0, 2, 0, 0);
            PecaConstruida peca = Por(tipoBorda, 1, 0, 0, lado: 1);

            ResultadoCaminhoPlataforma res = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(2, 0, 0),
                caminho);

            Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(res.primeiroObstaculo.tipo, Is.EqualTo(TipoObstaculoCaminho.Peca));
            Assert.That(res.primeiroObstaculo.idPeca, Is.EqualTo(peca.id));
            Assert.That(res.primeiroObstaculo.celulaAntes, Is.EqualTo(new CelulaAndar(1, 0, 0)));
            Assert.That(caminho.Count, Is.EqualTo(2));
            Assert.That(caminho[1], Is.EqualTo(new CelulaAndar(1, 0, 0)));
        }

        [TestCase(TiposPeca.Escada, 0)]
        [TestCase(TiposPeca.Escada, 1)]
        [TestCase(TiposPeca.Escada, 2)]
        [TestCase(TiposPeca.Escada, 3)]
        [TestCase(TiposPeca.EscadaMao, 0)]
        [TestCase(TiposPeca.EscadaMao, 1)]
        [TestCase(TiposPeca.EscadaMao, 2)]
        [TestCase(TiposPeca.EscadaMao, 3)]
        public void EscadaEEscadaDeMaoSobemEDescemNosDoisSentidos(string tipoEscada, int giro)
        {
            RetanguloFundacao(-2, 2, -2, 2);
            int dx = giro == 1 ? 1 : giro == 3 ? -1 : 0;
            int dz = giro == 0 ? 1 : giro == 2 ? -1 : 0;

            Por(TiposPeca.Pilar, dx, 0, dz, 2);
            Por(TiposPeca.Piso, dx, 1, dz);
            Por(TiposPeca.Pilar, dx * 2, 0, dz * 2, 2);
            Por(TiposPeca.Piso, dx * 2, 1, dz * 2);
            Por(tipoEscada, 0, 0, 0, giro: giro);

            var baseEntrada = new CelulaAndar(-dx, 0, -dz);
            var topo = new CelulaAndar(dx * 2, 1, dz * 2);

            ResultadoCaminhoPlataforma subida = busca.Calcular(mapa, baseEntrada, topo, caminho);
            Assert.That(subida.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(subida.passos, Is.EqualTo(3)); // (-d,0)->(0,0)->(d,1)->(2d,1)
            Assert.That(caminho[0], Is.EqualTo(baseEntrada));
            Assert.That(caminho[1], Is.EqualTo(new CelulaAndar(0, 0, 0)));
            Assert.That(caminho[2], Is.EqualTo(new CelulaAndar(dx, 1, dz)));
            Assert.That(caminho[3], Is.EqualTo(topo));

            ResultadoCaminhoPlataforma descida = busca.Calcular(mapa, topo, baseEntrada, caminho);
            Assert.That(descida.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(descida.passos, Is.EqualTo(3));
            Assert.That(caminho[0], Is.EqualTo(topo));
            Assert.That(caminho[caminho.Count - 1], Is.EqualTo(baseEntrada));
        }

        [Test]
        public void RampaBarraEntradaPelaLateralEPeloLadoAltoMasEscadaDeMaoPermiteLado()
        {
            // Rampa em (0,0,0) apontando +Z; acesso no andar 0 só pelas laterais (sem célula em (0,0,-1)).
            Fundacao(0, 0);
            Fundacao(1, 0);
            Fundacao(0, 1);
            Por(TiposPeca.Pilar, 0, 0, 1, 2);
            Por(TiposPeca.Piso, 0, 1, 1);
            PecaConstruida rampa = Por(TiposPeca.Escada, 0, 0, 0, giro: 0);

            // De (1,0,0) não entra lateralmente na rampa nem dá volta por (0,0,1) (lado alto bloqueado).
            ResultadoCaminhoPlataforma bloqueadoRampa = busca.Calcular(
                mapa,
                new CelulaAndar(1, 0, 0),
                new CelulaAndar(0, 1, 1),
                caminho);
            Assert.That(bloqueadoRampa.estado, Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));

            // Trocando para escada de mão no mesmo lugar, o acesso lateral no andar 0 funciona.
            mapa.Remover(rampa.id);
            Por(TiposPeca.EscadaMao, 0, 0, 0, giro: 0);
            ResultadoCaminhoPlataforma livreMao = busca.Calcular(
                mapa,
                new CelulaAndar(1, 0, 0),
                new CelulaAndar(0, 1, 1),
                caminho);
            Assert.That(livreMao.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(livreMao.passos, Is.EqualTo(2));

            // Mas se fechar o desembarque no andar 1 com uma parede, a escada de mão é barrada por ela.
            PecaConstruida paredeTopo = Por(TiposPeca.Parede, 0, 1, 0, lado: 0);
            ResultadoCaminhoPlataforma barradoNoTopo = busca.Calcular(
                mapa,
                new CelulaAndar(1, 0, 0),
                new CelulaAndar(0, 1, 1),
                caminho);
            Assert.That(barradoNoTopo.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(barradoNoTopo.primeiroObstaculo.idPeca, Is.EqualTo(paredeTopo.id));
            Assert.That(barradoNoTopo.primeiroObstaculo.celulaAntes, Is.EqualTo(new CelulaAndar(0, 0, 0)));
        }

        [Test]
        public void EscadaSobeDoisAndaresSeguidos()
        {
            RetanguloFundacao(0, 3, 0, 0);
            Por(TiposPeca.Pilar, 1, 0, 0, 2);
            Por(TiposPeca.Piso, 1, 1, 0);
            Por(TiposPeca.Pilar, 2, 0, 0, 2);
            Por(TiposPeca.Piso, 2, 1, 0);
            Por(TiposPeca.Pilar, 2, 1, 0, 2);
            Por(TiposPeca.Piso, 2, 2, 0);

            Por(TiposPeca.Escada, 0, 0, 0, giro: 1);    // (0,0,0) -> (1,1,0)
            Por(TiposPeca.EscadaMao, 1, 1, 0, giro: 1); // (1,1,0) -> (2,2,0)

            ResultadoCaminhoPlataforma res = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(2, 2, 0),
                caminho);

            Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(res.passos, Is.EqualTo(2));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(0, 0, 0)));
            Assert.That(caminho[1], Is.EqualTo(new CelulaAndar(1, 1, 0)));
            Assert.That(caminho[2], Is.EqualTo(new CelulaAndar(2, 2, 0)));
        }

        [Test]
        public void SalaFechadaEscolheRotaComMenosObstaculosEPecaCerta()
        {
            RetanguloFundacao(0, 3, 0, 2);
            // Sala fechada em (3,0,1): cercada por (2,0,1), (3,0,2) e (3,0,0).
            // No lado direto (x=1..3, z=1) colocamos DUAS paredes em série (2 obstáculos).
            PecaConstruida pReta1 = Por(TiposPeca.Parede, 1, 0, 1, lado: 1);
            PecaConstruida pReta2 = Por(TiposPeca.Parede, 2, 0, 1, lado: 1);
            // Nos lados norte e sul da sala fechada, colocamos apenas UMA parede cada (1 obstáculo).
            PecaConstruida pSul = Por(TiposPeca.Porta, 3, 0, 0, lado: 0); // fechada
            Por(TiposPeca.Parede, 3, 0, 1, lado: 0);

            // Origem em (0,0,0) -> mais perto de pSul pelo sul (0,0)->(1,0)->(2,0)->(3,0)->[pSul]->(3,1) com 1 obstáculo!
            // Mesmo (0,0)->(0,1)->(1,1)->[pReta1] sendo menos passos até a primeira parede, o caminho reto tem 2 obstáculos.
            ResultadoCaminhoPlataforma res = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(3, 0, 1),
                caminho);

            Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(res.totalObstaculos, Is.EqualTo(1));
            Assert.That(res.primeiroObstaculo.tipo, Is.EqualTo(TipoObstaculoCaminho.Peca));
            Assert.That(res.primeiroObstaculo.idPeca, Is.EqualTo(pSul.id));
            Assert.That(res.primeiroObstaculo.celulaAntes, Is.EqualTo(new CelulaAndar(3, 0, 0)));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(0, 0, 0)));
            Assert.That(caminho[caminho.Count - 1], Is.EqualTo(new CelulaAndar(3, 0, 0)));

            // Agora se abrirmos pSul e fecharmos apenas com duas paredes na única rota, devolve a PRIMEIRA delas.
            mapa.Remover(pSul.id);
            Por(TiposPeca.Parede, 2, 0, 0, lado: 1); // bloqueia acesso sul (total 2 obstáculos via sul se forçar, ou 1 via norte)
            Por(TiposPeca.Parede, 2, 0, 2, lado: 1); // bloqueia acesso norte também (agora sul/norte têm 2 obstáculos!)
            // Pelo centro (0,0)->(0,1)->(1,1)->[pReta1]->(2,1)->[pReta2]->(3,1): 2 obstáculos, 4 passos até destino (menos passos que sul/norte!).
            ResultadoCaminhoPlataforma resDuplo = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 0),
                new CelulaAndar(3, 0, 1),
                caminho);
            Assert.That(resDuplo.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(resDuplo.totalObstaculos, Is.EqualTo(2));
            Assert.That(resDuplo.primeiroObstaculo.idPeca, Is.EqualTo(pReta1.id));
            Assert.That(resDuplo.primeiroObstaculo.idPeca, Is.Not.EqualTo(pReta2.id));
            Assert.That(resDuplo.primeiroObstaculo.celulaAntes, Is.EqualTo(new CelulaAndar(1, 0, 1)));
        }

        [Test]
        public void EstacaoNoMeioDesviaQuandoLivreEBloqueiaQuandoUnicaRota()
        {
            RetanguloFundacao(0, 2, 0, 2);
            Estacao(1, 0, 1);

            // Com espaço ao redor, desvia da estação (0 obstáculos).
            ResultadoCaminhoPlataforma livre = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 1),
                new CelulaAndar(2, 0, 1),
                caminho);

            Assert.That(livre.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(livre.passos, Is.EqualTo(4));
            for (int i = 0; i < caminho.Count; i++)
                Assert.That(caminho[i], Is.Not.EqualTo(new CelulaAndar(1, 0, 1)));

            // Agora num corredor único com estação no meio (apagando o desvio com paredes).
            Por(TiposPeca.Parede, 0, 0, 0, lado: 0);
            Por(TiposPeca.Parede, 0, 0, 1, lado: 0);
            Por(TiposPeca.Parede, 2, 0, 0, lado: 0);
            Por(TiposPeca.Parede, 2, 0, 1, lado: 0);

            ResultadoCaminhoPlataforma bloqueado = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 1),
                new CelulaAndar(2, 0, 1),
                caminho);

            Assert.That(bloqueado.estado, Is.EqualTo(EstadoCaminhoPlataforma.Bloqueado));
            Assert.That(bloqueado.totalObstaculos, Is.EqualTo(1));
            Assert.That(bloqueado.primeiroObstaculo.tipo, Is.EqualTo(TipoObstaculoCaminho.Estacao));
            Assert.That(bloqueado.primeiroObstaculo.idPeca, Is.Zero);
            Assert.That(bloqueado.primeiroObstaculo.celula, Is.EqualTo(new CelulaAndar(1, 0, 1)));
            Assert.That(bloqueado.primeiroObstaculo.celulaAntes, Is.EqualTo(new CelulaAndar(0, 0, 1)));
            Assert.That(caminho.Count, Is.EqualTo(1));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(0, 0, 1)));

            // Remover a estação direto via AvisarEstacao também deve atualizar a versão do mapa.
            mapa.AvisarEstacao(1, 0, 1, false);
            Assert.That(busca.MapaMudou(mapa), Is.True);
            ResultadoCaminhoPlataforma liberado = busca.Calcular(
                mapa,
                new CelulaAndar(0, 0, 1),
                new CelulaAndar(2, 0, 1),
                caminho);
            Assert.That(liberado.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(liberado.passos, Is.EqualTo(2));
        }

        [Test]
        public void CasosDeBordaESemSaidaNaoQuebram()
        {
            // 1) Mapa vazio.
            ResultadoCaminhoPlataforma vazio = busca.Calcular(mapa, new CelulaAndar(0, 0, 0), new CelulaAndar(0, 0, 0), caminho);
            Assert.That(vazio.estado, Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(caminho, Is.Empty);

            // 2) Mapa null.
            ResultadoCaminhoPlataforma nulo = busca.Calcular(null, new CelulaAndar(0, 0, 0), new CelulaAndar(1, 0, 0), caminho);
            Assert.That(nulo.estado, Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(caminho, Is.Empty);

            // 3) Origem == destino no piso.
            Fundacao(0, 0);
            ResultadoCaminhoPlataforma igualNoPiso = busca.Calcular(mapa, new CelulaAndar(0, 0, 0), new CelulaAndar(0, 0, 0), caminho);
            Assert.That(igualNoPiso.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre));
            Assert.That(igualNoPiso.passos, Is.Zero);
            Assert.That(caminho.Count, Is.EqualTo(1));
            Assert.That(caminho[0], Is.EqualTo(new CelulaAndar(0, 0, 0)));

            // 4) Origem == destino fora do piso.
            ResultadoCaminhoPlataforma igualFora = busca.Calcular(mapa, new CelulaAndar(5, 0, 5), new CelulaAndar(5, 0, 5), caminho);
            Assert.That(igualFora.estado, Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(caminho, Is.Empty);

            // 5) Origem ou destino fora do piso / andar inválido.
            Assert.That(busca.Calcular(mapa, new CelulaAndar(0, 0, 0), new CelulaAndar(1, 0, 0), caminho).estado,
                Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(busca.Calcular(mapa, new CelulaAndar(1, 0, 0), new CelulaAndar(0, 0, 0), caminho).estado,
                Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(busca.Calcular(mapa, new CelulaAndar(0, -1, 0), new CelulaAndar(0, 0, 0), caminho).estado,
                Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(busca.Calcular(mapa, new CelulaAndar(0, 0, 0), new CelulaAndar(0, 3, 0), caminho).estado,
                Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));

            // 6) Duas partes desconectadas (sem piso ligando).
            Fundacao(3, 0);
            Assert.That(busca.Calcular(mapa, new CelulaAndar(0, 0, 0), new CelulaAndar(3, 0, 0), caminho).estado,
                Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(caminho, Is.Empty);

            // 7) Segundo andar existente sem escada ligando ao andar 0.
            Por(TiposPeca.Pilar, 0, 0, 0, 2);
            Por(TiposPeca.Piso, 0, 1, 0);
            Assert.That(busca.Calcular(mapa, new CelulaAndar(0, 0, 0), new CelulaAndar(0, 1, 0), caminho).estado,
                Is.EqualTo(EstadoCaminhoPlataforma.Inalcancavel));
            Assert.That(caminho, Is.Empty);
        }

        [Test]
        public void QuinhentosMapasAleatoriosBatemComBuscaIndependenteETemZeroAlocacao()
        {
            var rng = new Random(20261130);
            var pisos = new List<CelulaAndar>(256);

            double somaMs = 0d;
            double piorMs = 0d;
            int mapasLivres = 0;
            int mapasBloqueados = 0;
            int mapasInalcancaveis = 0;

            MapaConstrucao mapaPesado = null;
            CelulaAndar origemPesada = default;
            CelulaAndar destinoPesado = default;

            for (int iter = 0; iter < 500; iter++)
            {
                MapaConstrucao m = SortearMapa(rng, iter == 0, pisos);
                Assert.That(pisos.Count, Is.GreaterThanOrEqualTo(2));

                CelulaAndar orig = pisos[rng.Next(pisos.Count)];
                CelulaAndar dest = pisos[rng.Next(pisos.Count)];

                // Aquecimento antes da primeira medição para não contar JIT na estatística do pior tempo.
                if (iter == 0)
                    busca.Calcular(m, orig, dest, caminho, forcarRecalculo: true);

                long t0 = Stopwatch.GetTimestamp();
                ResultadoCaminhoPlataforma res = busca.Calcular(m, orig, dest, caminho, forcarRecalculo: true);
                double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                somaMs += ms;
                if (ms > piorMs) piorMs = ms;

                int custoBfs = BuscarLivreIndependenteBfs(m, orig, dest);
                if (custoBfs >= 0)
                {
                    Assert.That(res.estado, Is.EqualTo(EstadoCaminhoPlataforma.Livre), "Mapa #" + iter + " deveria ter caminho livre.");
                    Assert.That(res.passos, Is.EqualTo(custoBfs), "Mapa #" + iter + " divergiu no custo mínimo livre.");
                    ValidarCaminhoLivre(m, orig, dest, caminho);
                    mapasLivres++;
                }
                else
                {
                    Assert.That(res.estado, Is.Not.EqualTo(EstadoCaminhoPlataforma.Livre), "Mapa #" + iter + " não deveria dar caminho livre.");
                    if (res.estado == EstadoCaminhoPlataforma.Bloqueado)
                    {
                        ValidarCaminhoBloqueado(m, orig, caminho, res.primeiroObstaculo);
                        mapasBloqueados++;
                    }
                    else
                    {
                        Assert.That(caminho, Is.Empty);
                        mapasInalcancaveis++;
                    }
                }

                if (iter == 0)
                {
                    mapaPesado = m;
                    origemPesada = orig;
                    destinoPesado = dest;
                }
            }

            double mediaMs = somaMs / 500.0;
            TestContext.WriteLine(
                "CaminhoPlataforma 500 mapas sorteados (livres=" + mapasLivres +
                ", bloqueados=" + mapasBloqueados + ", inalcancaveis=" + mapasInalcancaveis +
                "): media=" + mediaMs.ToString("F6") + " ms, pior=" + piorMs.ToString("F6") + " ms.");

            // Confere 0 alocação depois de aquecer (tanto recalcular quanto reaproveitar cache em mapa 12x12x3).
            void AcaoMedida()
            {
                busca.Calcular(mapaPesado, origemPesada, destinoPesado, caminho, forcarRecalculo: true);
                busca.Calcular(mapaPesado, origemPesada, destinoPesado, caminho, forcarRecalculo: false);
            }

            AcaoMedida();
            int lixo = ContadorLixo.Alocacoes(AcaoMedida);
            Assert.That(lixo, Is.Zero, "Busca de caminho e consulta em cache devem ter 0 alocação após aquecer.");
        }

        private static MapaConstrucao SortearMapa(Random rng, bool forcarMaximo, List<CelulaAndar> pisos)
        {
            var m = new MapaConstrucao(new DadosJangada());
            pisos.Clear();

            int largura = forcarMaximo ? 12 : rng.Next(3, 13);
            int comp = forcarMaximo ? 12 : rng.Next(3, 13);
            int baseX = forcarMaximo ? -6 : rng.Next(-6, 4);
            int baseZ = forcarMaximo ? -6 : rng.Next(-6, 4);

            // 1) Fundações (com alguns buracos ocasionais após a primeira célula para testar desconexões e desvios).
            for (int x = baseX; x < baseX + largura; x++)
            {
                for (int z = baseZ; z < baseZ + comp; z++)
                {
                    if (!forcarMaximo && !(x == baseX && z == baseZ) && rng.Next(100) < 12) continue;
                    m.Dados.celulas.Add(new CelulaJangada(x, z, "fundacao"));
                    m.AvisarFundacao(x, z, true);
                    pisos.Add(new CelulaAndar(x, 0, z));
                }
            }

            // Garante ao menos 2 células no andar 0.
            if (pisos.Count < 2)
            {
                m.Dados.celulas.Add(new CelulaJangada(baseX + 1, baseZ, "fundacao"));
                m.AvisarFundacao(baseX + 1, baseZ, true);
                pisos.Add(new CelulaAndar(baseX + 1, 0, baseZ));
            }

            // 2) Pilares e pisos nos andares 1 e 2.
            int andaresMax = forcarMaximo ? 3 : rng.Next(1, 4);
            for (int a = 0; a < andaresMax - 1; a++)
            {
                for (int x = baseX; x < baseX + largura; x++)
                {
                    for (int z = baseZ; z < baseZ + comp; z++)
                    {
                        if (!m.TemPiso(x, a, z)) continue;
                        if (rng.Next(100) < 40)
                        {
                            var lpPilar = new LugarPeca(TiposPeca.Pilar, x, a, z, rng.Next(3), 0);
                            if (LogicaConstrucao3D.Validar(m, lpPilar) == MotivoConstrucao.Pode)
                                m.Adicionar(lpPilar);
                        }
                    }
                }

                for (int x = baseX; x < baseX + largura; x++)
                {
                    for (int z = baseZ; z < baseZ + comp; z++)
                    {
                        if (!forcarMaximo && rng.Next(100) < 35) continue;
                        var lpPiso = new LugarPeca(TiposPeca.Piso, x, a + 1, z);
                        if (LogicaConstrucao3D.Validar(m, lpPiso) == MotivoConstrucao.Pode)
                        {
                            m.Adicionar(lpPiso);
                            pisos.Add(new CelulaAndar(x, a + 1, z));
                        }
                    }
                }
            }

            // 3) Escadas e escadas de mão ligando os andares (tentando várias células).
            for (int a = 0; a < andaresMax - 1; a++)
            {
                int tentativasEscada = forcarMaximo ? 12 : rng.Next(0, 6);
                for (int t = 0; t < tentativasEscada; t++)
                {
                    int x = rng.Next(baseX, baseX + largura);
                    int z = rng.Next(baseZ, baseZ + comp);
                    int giro = rng.Next(4);
                    string tipo = rng.Next(2) == 0 ? TiposPeca.Escada : TiposPeca.EscadaMao;
                    var lpEsc = new LugarPeca(tipo, x, a, z, 0, giro);
                    if (LogicaConstrucao3D.Validar(m, lpEsc) == MotivoConstrucao.Pode)
                        m.Adicionar(lpEsc);
                }
            }

            // 4) Bordas (paredes, janelas, meia-paredes, cercas, portas abertas e fechadas).
            string[] tiposBorda =
            {
                TiposPeca.Parede, TiposPeca.Janela, TiposPeca.MeiaParede, TiposPeca.Cerca, TiposPeca.Porta
            };
            for (int a = 0; a < andaresMax; a++)
            {
                for (int x = baseX; x < baseX + largura; x++)
                {
                    for (int z = baseZ; z < baseZ + comp; z++)
                    {
                        for (int lado = 0; lado < 2; lado++)
                        {
                            if (rng.Next(100) >= 24) continue;
                            string tipo = tiposBorda[rng.Next(tiposBorda.Length)];
                            var lpBorda = new LugarPeca(tipo, x, a, z, lado, 0);
                            if (LogicaConstrucao3D.Validar(m, lpBorda) == MotivoConstrucao.Pode)
                            {
                                PecaConstruida p = m.Adicionar(lpBorda);
                                if (tipo == TiposPeca.Porta && rng.Next(2) == 0)
                                    p.aberta = true;
                            }
                        }
                    }
                }
            }

            // 5) Estações espalhadas.
            int tentativasEstacao = forcarMaximo ? 16 : rng.Next(0, 8);
            for (int t = 0; t < tentativasEstacao; t++)
            {
                CelulaAndar c = pisos[rng.Next(pisos.Count)];
                if (LogicaConstrucao3D.ValidarEstacao(m, c.x, c.andar, c.z) == MotivoConstrucao.Pode)
                {
                    m.Dados.estacoes.Add(new DadosEstacao(c.x, c.z, "grelha") { andar = c.andar });
                    m.AvisarEstacao(c.x, c.andar, c.z, true);
                }
            }

            return m;
        }

        private static int BuscarLivreIndependenteBfs(MapaConstrucao m, CelulaAndar origem, CelulaAndar destino)
        {
            if (origem.andar < 0 || origem.andar >= MedidasJangada.MaximoAndares) return -1;
            if (destino.andar < 0 || destino.andar >= MedidasJangada.MaximoAndares) return -1;
            if (!m.TemPiso(origem.x, origem.andar, origem.z) || !m.TemPiso(destino.x, destino.andar, destino.z)) return -1;
            if (origem == destino) return 0;

            int[] dx = { 0, 1, 0, -1 };
            int[] dz = { 1, 0, -1, 0 };

            var fila = new Queue<CelulaAndar>();
            var dist = new Dictionary<CelulaAndar, int>();
            fila.Enqueue(origem);
            dist[origem] = 0;

            while (fila.Count > 0)
            {
                CelulaAndar u = fila.Dequeue();
                int dAtual = dist[u];
                if (u == destino) return dAtual;

                PecaConstruida escU = m.Escada(u.x, u.andar, u.z);
                bool uRampa = escU != null && escU.tipo == TiposPeca.Escada;

                if (uRampa)
                {
                    int g = ((escU.giro % 4) + 4) % 4;
                    TentarHorizontalLivre(m, u, -dx[g], -dz[g], dAtual, fila, dist);
                    if (u.andar + 1 < 3)
                        TentarSubidaLivre(m, u, dx[g], dz[g], dAtual, fila, dist);
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                        TentarHorizontalLivre(m, u, dx[i], dz[i], dAtual, fila, dist);

                    if (escU != null && escU.tipo == TiposPeca.EscadaMao && u.andar + 1 < 3)
                    {
                        int g = ((escU.giro % 4) + 4) % 4;
                        TentarSubidaLivre(m, u, dx[g], dz[g], dAtual, fila, dist);
                    }
                }

                if (u.andar > 0)
                {
                    for (int g = 0; g < 4; g++)
                    {
                        var v = new CelulaAndar(u.x - dx[g], u.andar - 1, u.z - dz[g]);
                        if (!m.TemPiso(v.x, v.andar, v.z) || m.TemEstacao(v.x, v.andar, v.z)) continue;
                        PecaConstruida escV = m.Escada(v.x, v.andar, v.z);
                        if (escV == null || (escV.tipo != TiposPeca.Escada && escV.tipo != TiposPeca.EscadaMao)) continue;
                        if (((escV.giro % 4) + 4) % 4 != g) continue;
                        if (BordaBloqueiaBfs(m, u.x, u.andar, u.z, -dx[g], -dz[g])) continue;
                        if (!dist.ContainsKey(v))
                        {
                            dist[v] = dAtual + 1;
                            fila.Enqueue(v);
                        }
                    }
                }
            }

            return -1;
        }

        private static void TentarHorizontalLivre(
            MapaConstrucao m, CelulaAndar u, int mx, int mz, int dAtual,
            Queue<CelulaAndar> fila, Dictionary<CelulaAndar, int> dist)
        {
            var v = new CelulaAndar(u.x + mx, u.andar, u.z + mz);
            if (!m.TemPiso(v.x, v.andar, v.z) || m.TemEstacao(v.x, v.andar, v.z)) return;
            PecaConstruida escV = m.Escada(v.x, v.andar, v.z);
            if (escV != null && escV.tipo == TiposPeca.Escada)
            {
                int g = ((escV.giro % 4) + 4) % 4;
                int gx = g == 1 ? 1 : g == 3 ? -1 : 0;
                int gz = g == 0 ? 1 : g == 2 ? -1 : 0;
                if (gx != mx || gz != mz) return;
            }
            if (BordaBloqueiaBfs(m, u.x, u.andar, u.z, mx, mz)) return;
            if (!dist.ContainsKey(v))
            {
                dist[v] = dAtual + 1;
                fila.Enqueue(v);
            }
        }

        private static void TentarSubidaLivre(
            MapaConstrucao m, CelulaAndar u, int mx, int mz, int dAtual,
            Queue<CelulaAndar> fila, Dictionary<CelulaAndar, int> dist)
        {
            var v = new CelulaAndar(u.x + mx, u.andar + 1, u.z + mz);
            if (!m.TemPiso(v.x, v.andar, v.z) || m.TemEstacao(v.x, v.andar, v.z)) return;
            PecaConstruida escV = m.Escada(v.x, v.andar, v.z);
            if (escV != null && escV.tipo == TiposPeca.Escada)
            {
                int g = ((escV.giro % 4) + 4) % 4;
                int gx = g == 1 ? 1 : g == 3 ? -1 : 0;
                int gz = g == 0 ? 1 : g == 2 ? -1 : 0;
                if (gx != mx || gz != mz) return;
            }
            if (BordaBloqueiaBfs(m, u.x, u.andar + 1, u.z, mx, mz)) return;
            if (!dist.ContainsKey(v))
            {
                dist[v] = dAtual + 1;
                fila.Enqueue(v);
            }
        }

        private static bool BordaBloqueiaBfs(MapaConstrucao m, int x, int a, int z, int mx, int mz)
        {
            int bx = mx == -1 ? x - 1 : x;
            int bz = mz == -1 ? z - 1 : z;
            int lado = mz != 0 ? 0 : 1;
            PecaConstruida p = m.Borda(bx, a, bz, lado);
            return p != null && !(p.tipo == TiposPeca.Porta && p.aberta);
        }

        private static void ValidarCaminhoLivre(MapaConstrucao m, CelulaAndar orig, CelulaAndar dest, List<CelulaAndar> lista)
        {
            Assert.That(lista.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(lista[0], Is.EqualTo(orig));
            Assert.That(lista[lista.Count - 1], Is.EqualTo(dest));
            for (int i = 0; i < lista.Count; i++)
            {
                CelulaAndar c = lista[i];
                Assert.That(m.TemPiso(c.x, c.andar, c.z), Is.True);
                if (i > 0) Assert.That(m.TemEstacao(c.x, c.andar, c.z), Is.False);
            }
        }

        private static void ValidarCaminhoBloqueado(MapaConstrucao m, CelulaAndar orig, List<CelulaAndar> lista, ObstaculoCaminho obs)
        {
            Assert.That(lista.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(lista[0], Is.EqualTo(orig));
            Assert.That(obs.tipo, Is.Not.EqualTo(TipoObstaculoCaminho.Nenhum));
            Assert.That(lista[lista.Count - 1], Is.EqualTo(obs.celulaAntes));

            if (obs.tipo == TipoObstaculoCaminho.Estacao)
            {
                Assert.That(m.TemEstacao(obs.celula.x, obs.celula.andar, obs.celula.z), Is.True);
            }
            else
            {
                PecaConstruida p = m.Borda(obs.celula.x, obs.celula.andar, obs.celula.z, obs.lado);
                Assert.That(p, Is.Not.Null);
                Assert.That(p.id, Is.EqualTo(obs.idPeca));
                Assert.That(p.tipo == TiposPeca.Porta && p.aberta, Is.False);
            }
        }
    }
}
