using System.Globalization;
using Hoss.Domain;

namespace Hoss.Ui.Text;

public sealed partial record Words
{
  /// <summary>
  /// Neutral Latin American Spanish, tú (owner). Game words follow docs/spanish-glossary.md: apuesta (bid), mano (trick),
  /// ronda (a hand), paso (pass), trump and bar kept in English, Hoss a name. Lines are fitted to their slots (Spanish
  /// runs 20-30% longer), and a player's gender is never assumed.
  /// </summary>
  public static Words Spanish { get; } = new()
  {
    Language = Language.Spanish,
    Tag = "es",
    Culture = CultureInfo.GetCultureInfo("es-419"),
    Corner = new()
    {
      Sound = "Sonido",
      SoundOnHint = "Sonido activado: toca para silenciar todo",
      MutedHint = "Silenciado: toca para activar el sonido",
      Settings = "Ajustes",
      Feedback = "Enviar comentarios",
      Home = "Inicio",
    },
    Settings = new()
    {
      Title = "AJUSTES",
      Close = "Cerrar ajustes",
      Sound = "Sonido",
      SoundLine = "Sonidos suaves para las cartas, las manos y tu turno",
      Vibration = "Vibración",
      VibrationLine = "Toques suaves en el teléfono cuando caen las cartas, en tu turno y al final",
      Music = "Música",
      MusicLine = "Una melodía tranquila para cada tema",
      Guided = "Guiado",
      GuidedLine = "Atenúa y bloquea las cartas que no puedes jugar (para empezar)",
      Reactions = "Reacciones",
      ReactionsLine = "Gritos cortos de la mesa cuando pasa algo",
      Theme = "Tema",
      Wood = "Mesa de madera",
      Neon = "Neón",
      Language = "Idioma",
      SupportHoss = "Apoya a Hoss",
      SupportLine = "Las propinas opcionales ayudan a pagar el servidor",
    },
    Update = new()
    {
      RecommendedTitle = "ACTUALIZACIÓN DISPONIBLE",
      RecommendedBody = "Hay una versión más reciente de Hoss en el App Store con las últimas mejoras y correcciones.",
      RecommendedAction = "ACTUALIZAR AHORA",
      Dismiss = "AHORA NO",
      Close = "Cerrar aviso de actualización",
      MandatoryTitle = "ACTUALIZACIÓN OBLIGATORIA",
      MandatoryBody = "Esta versión de Hoss ya no es compatible. Actualiza desde el App Store para seguir jugando.",
      MandatoryAction = "ACTUALIZAR HOSS",
    },
    Support = new()
    {
      Title = "APOYA A HOSS",
      Close = "Cerrar apoyo",
      Line = "Hoss es gratis y no tiene anuncios. Si te alegra, una propina opcional ayuda a mantener la mesa.",
      Coffee = "CAFÉ",
      Pizza = "PIZZA",
      Feast = "FESTÍN",
      Thanked = "Gracias por mantener a Hoss en la mesa.",
      Failed = "No se pudo completar la propina. Inténtalo otra vez.",
      Unavailable = "Las propinas no están disponibles ahora.",
      GameWonButton = "APOYAR",
      WebSupport = "ABRIR PÁGINA DE PROPINA",
    },
    Feedback = new()
    {
      Title = "ENVIAR COMENTARIOS",
      Thanks = "¡Gracias! Leemos cada nota.",
      Close = "CERRAR",
      About = "¿De qué se trata?",
      Category = category => category switch
      {
        FeedbackCategory.Bug => "ERROR",
        FeedbackCategory.Idea => "IDEA",
        _ => "OTRO",
      },
      Prompt = "¿QUÉ PASÓ, O QUÉ TE GUSTARÍA?",
      Failed = "No se pudo enviar. Tu texto sigue aquí: inténtalo de nuevo.",
      Cancel = "CANCELAR",
      Send = "ENVIAR",
    },
    Bots = new()
    {
      Close = "Cerrar",
      LastTime = "LA ÚLTIMA VEZ",
      Now = "AHORA",
      Level = level => level switch
      {
        BotLevel.Easy => "FÁCIL",
        BotLevel.Medium => "MEDIO",
        _ => "DIFÍCIL",
      },
      LevelLine = level => level switch
      {
        BotLevel.Easy => "Bots tranquilos · ideales para aprender",
        BotLevel.Medium => "Apuestan y juegan con calma",
        _ => "Cuentan cada carta · juegan para ganar",
      },
      Bot = level => level switch
      {
        BotLevel.Easy => "Bot fácil",
        BotLevel.Medium => "Bot medio",
        _ => "Bot difícil",
      },
      AddTitle = "AGREGAR UN BOT",
      AddLine = us => $"Se sienta con {(us ? "NOSOTROS" : "ELLOS")} · listo al instante.",
      ChangeTitle = "CAMBIAR NIVEL",
      ChangeLine = name => $"Elige cómo juega {name}.",
      PlayTitle = "JUGAR CON BOTS",
      PlayLine = "Tú y un bot de pareja contra dos bots.",
    },
    Landing = new()
    {
      Tagline = "4 JUGADORES · 2 EQUIPOS · A 31",   // "HASTA 31" wrapped on neon at 390 wide
      YourName = "Tu nombre",
      NamePlaceholder = "Tu nombre",
      NameFirst = "Primero tu nombre",
      FriendsTitle = "JUGAR CON AMIGOS",
      FriendsLine = "Mesa nueva · con código",
      BotsTitle = "JUGAR CON BOTS",
      BotsLine = "Reparte ya · Fácil o Medio",
      BotsLineWithHard = "Fácil, Medio o Difícil",   // "Reparte ya · " too wrapped on neon at 390 wide
      GotACode = "¿TIENES UN CÓDIGO?",
      CodePlaceholder = "6 cifras · entras con la última",
      NoSuchGame = code => $"No hay partida {code}. Revisa el código.",
      CodeUnreachable = "No hay conexión con el servidor. Inténtalo otra vez.",
      Greetings = new()
      {
        Welcome = n => $"Toma asiento, {n}.",
        Morning = [n => $"¿Una partida mañanera, {n}?", n => $"¿Café y cartas, {n}?"],
        Afternoon = [n => $"¿Una partida por la tarde, {n}?"],
        Evening = [n => $"¿Una partida esta noche, {n}?"],
        Night = [n => $"¿Una partida nocturna, {n}?", n => $"¿Desvelándote, {n}?"],
        Any =
        [
          n => $"¿Vienes por más, {n}?",
          n => $"Qué gusto verte, {n}.",
          n => $"¡Hola de nuevo, {n}!",
          n => $"La mesa te extrañaba, {n}.",
          n => $"¿Otra partida, {n}?",
          n => $"¿Con suerte hoy, {n}?",
          n => $"Las cartas te esperan, {n}.",
          n => $"¿Apostamos fuerte hoy, {n}?",
          n => $"¿Repartimos, {n}?",
        ],
      },
      ChangeName = "Cambiar nombre",
      NewToHoss = "¿Primera vez?",
      LearnToPlay = "APRENDE A JUGAR",
      KeepLearning = "SIGUE APRENDIENDO",
      DownloadInAppStore = "Descargar en el App Store",
      WhatsNew = "Novedades",
      Records = "Récords",
      NewSince = "NUEVO DESDE TU ÚLTIMA PARTIDA",
      DismissNews = "Descartar las novedades",
      More = count => $"· y {count} más",
      BackToYourGame = "Vuelve a tu partida",
      GameCode = code => $"PARTIDA {code}",
      Stage = (stage, number) => stage switch
      {
        GameStage.Lobby => $"En la sala · {number}/4 en la mesa",
        GameStage.ReadyToDeal => $"Ronda {number} · repartiendo",
        GameStage.Bidding => $"Ronda {number} · apuestas",
        GameStage.SelectingTrump => $"Ronda {number} · eligiendo trump",
        GameStage.Exchanging => $"Ronda {number} · cambio de Hoss",
        _ => $"Ronda {number} · jugando",
      },
      Us = "NOSOTROS",
      Them = "ELLOS",
      Resume = "Continuar",
      Forget = code => $"Olvidar la partida {code}",
      StillIn = code => $"Sigues en la partida {code}",
      StillInLine = "Tu asiento allá te espera; la nueva partida toma su lugar aquí.",
      // CONTINUAR (the owner's pick) / NUEVA (owner's review: EMPEZAR OTRA touched its button's edges on a phone).
      ResumeAnswer = "CONTINUAR",
      StartNew = "NUEVA",
      TablesFull = "Todas las mesas están llenas",
      TablesFullLine = "Vuelve a intentarlo en unos minutos. Con un código todavía puedes unirte a una mesa.",
      BotTablesFull = "Las mesas con bots están llenas",
      BotTablesFullLine = "Puedes jugar con amigos o volver a intentarlo en unos minutos.",
      TablesFullOk = "OK",
      TablesFullRetry = "REINTENTAR",
    },
    Lobby = new()
    {
      PageTitle = code => $"Hoss · Partida {code}",
      Back = "Salir de la sala",
      Title = "SALA",
      CodeCaption = "CÓDIGO · COMPÁRTELO CON 3 AMIGOS",
      YourName = "TU NOMBRE",
      NamePlaceholder = "Tu nombre",
      NameHelp = "Elige un equipo para sentarte.",
      EveryoneReady = "¡La mesa está lista!",
      WaitingForPlayers = seated => $"Esperando jugadores · {seated}/4",
      WaitingForReady = ready => $"Esperando que todos confirmen · {ready}/4",
      ReadyButton = "¡A jugar!",
      ReadyDone = "Confirmado",
      Us = "NOSOTROS",
      Them = "ELLOS",
      OpenTeam = "EQUIPO LIBRE",
      Team = names => "EQUIPO " + names,
      And = " Y ",
      EmptySeat = "Asiento libre",
      AddBot = "BOT",   // after the button's +: "AGREGAR BOT" overflowed neon's seat at 390 wide
      AddBotTo = team => $"Agregar un bot a {team}",
      AddBotToYourTeam = "Agregar un bot a tu equipo",
      AddBotToOtherTeam = "Agregar un bot al otro equipo",
      ChangeLevel = (name, bot) => $"{name}, {bot}. Cambiar nivel",
      You = " (tú)",
      Join = "Unirme",
      Ready = "Confirmado",
      NotReady = "Por confirmar",
    },
    Invite = new()
    {
      Invite = "INVITAR",
      Copy = "COPIAR ENLACE",
      Copied = "¡COPIADO!",
      ShareTitle = code => $"Únete a mi mesa de Hoss · código {code}",
    },
    Leave = new()
    {
      Question = "¿Salir de la partida?",
      ComeBack = "Puedes volver desde la página de inicio.",
      TableLine = "¿Salir de la partida? Alguien en la mesa puede darle tu asiento a un bot; puedes volver desde la página de inicio.",
      Stay = "QUEDARME",
      Leave = "SALIR",
    },
    Links = new()
    {
      About = "Acerca de Hoss",
      HowToPlay = "Cómo jugar",
      HowToPlayPath = "/como-jugar",
      Privacy = "Privacidad",
      Support = "Ayuda",
    },
    Preview = new()
    {
      Title = "Hoss: un juego de cartas para dos equipos",
      Description = "Di cuántas manos ganará tu equipo, elige el trump o ve de Hoss y gana las seis a solas. Juega en el navegador, con amigos o con bots. Sin registro.",
      InviteTitle = "Únete a una partida de Hoss",
      InviteDescription = "Te invitan a una partida de Hoss, un juego de cartas para dos equipos de dos. Abre el enlace, elige equipo y a jugar. Sin registro.",
      Picture = "El letrero de Hoss, \"Bid big. Go Hoss.\", junto a unas cartas de picas con las dos jotas negras al frente.",
      Locale = "es_LA",
    },
    Table = SpanishTable(),
    Coach = SpanishCoach(),
    Errors = SpanishErrors(),
    Waiting = new()
    {
      ReadOut = "Estamos preparando Hoss. Un momento.",
      Line = scene => scene switch
      {
        WaitingScene.Table => "Estamos poniendo la mesa...",
        WaitingScene.Shuffle => "Barajando las cartas...",
        WaitingScene.Bots => "Despertando a los bots...",
        WaitingScene.Jacks => "Sacándoles brillo a las jotas...",
        WaitingScene.Seat => "Guardándote un buen asiento...",
        WaitingScene.Suit => "Recordándoles a los bots que sigan el palo...",
        WaitingScene.Count => "Practicando cómo contar hasta 31...",
        WaitingScene.Crown => "Alguien siente que viene un Hoss...",
        _ => "Seguimos en eso. ¡Gracias por esperar!",
      },
      Support = "Esta espera va por nuestra cuenta. Tu apoyo ayuda a que Hoss siga siendo rápido.",
    },
    Rules = new()
    {
      Lines =
      [
        "Cuatro jugadores en dos equipos; las parejas se sientan frente a frente. 24 cartas, del 9 al A; seis para cada quien.",
        "Cada quien apuesta una vez, empezando a la izquierda de quien reparte: paso, de 1 a 6 manos, o Hoss (jugar a solas por las 6). Si todos pasan, quien reparte tiene que apostar. Después de un Hoss, los demás tienen unos segundos para responder con un Doble Hoss, y se lo queda quien lo pida al final.",
        "La apuesta más alta elige el trump y sale en la primera mano. La jota del trump (bar derecho) es la más alta, luego la otra jota de ese color (bar izquierdo, que cuenta como trump), luego A K Q 10 9 del trump.",
        "Sigue el palo que salió si puedes. Gana el trump más alto; si no hay, la carta más alta del palo que salió.",
        "Solo suma o resta el equipo que apostó: las manos que ganó si cumplió la apuesta, menos la apuesta si no. La ronda termina en cuanto ya no puede cumplirla. Un Hoss vale ±12 (Doble Hoss ±24), así que termina con la primera mano que gana el otro equipo. Gana el primero en llegar a 31.",
      ],
    },
    FirstGame = SpanishFirstGame(),
    HowToPlay = new()
    {
      PageTitle = "Cómo jugar Hoss: apuestas, trump y los bars",
      Description = "Hoss es un juego de cartas para dos equipos de dos. Aprende a apostar, el orden del trump y sus dos bars, cómo ir de Hoss y cómo se llega a 31.",
      Title = "Cómo jugar Hoss",
      Lead = "Hoss es un juego de cartas para dos equipos de dos. En cada ronda, el equipo que apuesta más alto elige el trump e intenta ganar las manos que apostó.",
      OtherLanguage = "Read in English",
      ShortTitle = "Las reglas en breve",
      TrumpTitle = "El trump y los dos bars",
      Trump = "Digamos que quien gana la apuesta elige picas. La jota de picas es el bar derecho, la carta más alta de todas. La otra jota negra, la de tréboles, es el bar izquierdo: la segunda más alta. Después van el as, el rey, la reina, el diez y el nueve de picas.",
      LeftBar = "El bar izquierdo es una pica durante toda la ronda. Sigue el palo cuando salen picas, y no lo sigue cuando salen tréboles.",
      OtherSuits = "Los otros palos van así: as, rey, reina, jota, diez, nueve. Esta vez los tréboles no tienen jota: se fue al trump. Cualquier trump le gana a cualquier carta que no lo sea, y una carta de otro palo no puede ganar la mano.",
      BiddingTitle = "Las apuestas",
      Bidding = "Una apuesta es cuántas de las seis manos ganará tu equipo. Pasas, o apuestas más alto que todas las apuestas anteriores. Quien reparte apuesta al final. Si los tres primeros pasan, quien reparte tiene que apostar al menos 1.",
      Example = "Apuesta 3 y gana 4, y tu equipo suma 4. Si gana menos de 3, pierde 3. El otro equipo no suma nada en ningún caso.",
      HossTitle = "Ir de Hoss",
      Alone = "Un Hoss es apostar que ganarás las seis manos a solas, mientras tu pareja no juega esa ronda. Con él terminan las apuestas, salvo que a los otros tres, incluida la pareja de quien lo pidió, se les pregunta a la vez si piden un Doble Hoss, aunque ya hayan apostado o pasado. Un Doble Hoss cancela el Hoss, y quien lo pidió juega a solas en su lugar. Si lo piden varios, se lo queda quien lo pidió al final. Tienen unos segundos, y no responder es pasar.",
      Swap = "Quien va a solas puede cambiar una carta después de elegir el trump: elige una carta para dejar y le pide a su pareja su mejor carta, o la mejor de un palo. La pareja puede dar cualquiera de sus cartas.",
      EndTitle = "Las rondas y la partida",
      End = "Quien gana la apuesta sale en la primera mano, y quien gana una mano sale en la siguiente. Un equipo que ya cumplió su apuesta sigue jugando, porque las manos de más también suman. Luego reparte el siguiente asiento, en el sentido del reloj. El marcador puede bajar de cero, y gana el primer equipo en llegar a 31 o más.",
      PlayTitle = "Juega una ronda",
      Play = "Puedes jugar en el navegador, con amigos o con bots. Los bots fáciles son buenos para aprender.",
      PlayLink = "Jugar Hoss",
      FullRules = "Las reglas completas, con cada decisión sobre los casos raros (en inglés):",
    },
  };
}
