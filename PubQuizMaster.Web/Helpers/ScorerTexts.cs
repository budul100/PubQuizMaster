using System.Globalization;

namespace PubQuizMaster.Web.Helpers;

/// <summary>
/// Texts of the scorer page in one language. Every entry holds its text in all languages (same order as
/// ScorerLanguages.Codes), so a missing translation cannot happen. An unknown key shows the key itself.
/// </summary>
public sealed class ScorerTexts(string language)
{
    #region Private Fields

    private static readonly Dictionary<string, string[]> entries = new()
    {
        // Header
        ["Header.Scorer"] = ["Scorer", "Auswertung"],
        ["Header.Language"] = ["Language", "Sprache"],
        ["Help.Call"] = ["Call the quizmaster", "Spielleitung rufen"],
        ["Help.Cancel"] = ["Cancel the call", "Ruf abbrechen"],
        ["Help.Called"] = [
            "The quizmaster is called. Stay at your table, tap the bell again to cancel.",
            "Die Spielleitung wurde gerufen. Bleib an deinem Tisch, zum Abbrechen die Glocke erneut tippen."],
        ["Overview.Open"] = ["Overview", "Übersicht"],
        ["Scoring.Back"] = ["Back to scoring", "Zurück zur Wertung"],
        ["Practice.Badge"] = ["Practice", "Übung"],
        ["Practice.End"] = ["End practice", "Übung beenden"],
        ["Common.Dismiss"] = ["Dismiss", "Schließen"],

        // Teams added during the round
        ["Team.NewHint"] = [
            "New team, insert its sheet into your stack:",
            "Neues Team, Bogen in den Stapel einsortieren:"],
        ["Team.OnTop"] = ["{0} (on top)", "{0} (ganz oben)"],
        ["Team.After"] = ["{0} (after {1})", "{0} (nach {1})"],

        // Connect
        ["Connect.Title"] = ["Scorer Identification", "Scorer-Anmeldung"],
        ["Connect.Intro"] = [
            "Enter your assigned Scorer ID to join the session.",
            "Gib deine zugewiesene Scorer-ID ein, um der Runde beizutreten."],
        ["Connect.IdLabel"] = ["Scorer ID", "Scorer-ID"],
        ["Connect.IdPlaceholder"] = ["e.g. k7m2x9qp4a", "z. B. k7m2x9qp4a"],
        ["Connect.Join"] = ["Join session", "Beitreten"],
        ["Connect.Invalid"] = ["Please enter a valid Scorer ID.", "Bitte eine gültige Scorer-ID eingeben."],
        ["Connect.Unknown"] = [
            "Unknown Scorer ID. Please check the code and try again.",
            "Unbekannte Scorer-ID. Bitte den Code prüfen und erneut versuchen."],
        ["Connect.Error"] = ["Connection error: {0}", "Verbindungsfehler: {0}"],
        ["Round.ReloadFailed"] = [
            "Failed to reload assignment: {0}",
            "Zuteilung konnte nicht neu geladen werden: {0}"],

        // Waiting
        ["Waiting.Live"] = ["waiting for the next round", "warte auf die nächste Runde"],
        ["Waiting.NotStarted"] = ["the quiz night has not started yet", "der Quizabend hat noch nicht begonnen"],
        ["Waiting.Sheets"] = ["Your sheets (preliminary)", "Deine Bögen (vorläufig)"],
        ["Waiting.NoTeams"] = ["No teams assigned yet.", "Noch keine Teams zugewiesen."],
        ["Waiting.How"] = ["How it works", "So funktioniert's"],
        ["Waiting.Sort"] = ["1. Sort", "1. Sortieren"],
        ["Waiting.SortHint"] = [
            "Stack the sheets in the order shown",
            "Bögen in der gezeigten Reihenfolge stapeln"],
        ["Waiting.Score"] = ["2. Score", "2. Werten"],
        ["Waiting.ScoreHint"] = [
            "By question through all sheets, or by sheet through all questions",
            "Frage für Frage durch alle Bögen oder Bogen für Bogen durch alle Fragen"],
        ["Waiting.Check"] = ["3. Check", "3. Prüfen"],
        ["Waiting.CheckHint"] = [
            "Review the overview, fix by tapping, work off open answers",
            "Übersicht prüfen, durch Tippen korrigieren, offene Antworten nachtragen"],
        ["Waiting.Keyboard"] = [
            "With a keyboard: J or 1 correct, N or 0 incorrect, arrows to move, M to switch the mode, O for the overview.",
            "Mit Tastatur: J oder 1 richtig, N oder 0 falsch, Pfeile zum Navigieren, M zum Wechseln des Modus, O für die Übersicht."],
        ["Waiting.Practice"] = ["Practice", "Üben"],
        ["Waiting.Title"] = ["Waiting for the next round", "Warten auf die nächste Runde"],
        ["Waiting.NoAssignment"] = ["No active assignment for", "Keine aktive Zuteilung für"],
        ["Waiting.Updates"] = [
            "This page updates automatically as soon as the host starts a round.",
            "Diese Seite aktualisiert sich automatisch, sobald die Spielleitung eine Runde startet."],
        ["Waiting.ChangeId"] = ["Use a different Scorer ID", "Andere Scorer-ID verwenden"],
        ["Practice.Ended"] = ["{0} started, practice ended.", "{0} gestartet, Übung beendet."],

        // Sorting and scoring modes
        ["Sort.Intro"] = [
            "Sort your physical answer sheets in this top-to-bottom order:",
            "Sortiere deine Antwortbögen in dieser Reihenfolge von oben nach unten:"],
        ["Mode.Choose"] = [
            "How do you want to score? You can switch at any time.",
            "Wie möchtest du werten? Du kannst jederzeit wechseln."],
        ["Mode.Label"] = ["Scoring mode", "Wertungsmodus"],
        ["Mode.ByQuestion"] = ["By question", "Pro Frage"],
        ["Mode.ByQuestionHint"] = ["One question, all sheets", "Eine Frage, alle Bögen"],
        ["Mode.ByTeam"] = ["By team", "Pro Team"],
        ["Mode.ByTeamHint"] = ["One sheet, all questions", "Ein Bogen, alle Fragen"],
        ["Practice.ModesHint"] = [
            "Practice: try both modes. By question you go through all sheets for each question, " +
            "by team through all questions of one sheet. Switch with the symbols above at any time, " +
            "also after every sheet.",
            "Übung: Probiere beide Modi aus. Pro Frage gehst du für jede Frage alle Bögen durch, " +
            "pro Team alle Fragen eines Bogens. Wechseln kannst du jederzeit mit den Symbolen oben, " +
            "auch nach jedem Bogen."],

        // Scoring
        ["Scoring.QuestionOf"] = ["Question {0} of {1}", "Frage {0} von {1}"],
        ["Scoring.TeamOf"] = ["Team {0} of {1}", "Team {0} von {1}"],
        ["Scoring.PreviousTitle"] = ["Go back to the previous entry", "Zurück zum vorherigen Eintrag"],
        ["Scoring.PreviousLabel"] = ["Previous: {0} · Q{1}", "Zuvor: {0} · F{1}"],
        ["Scoring.Question"] = ["Question", "Frage"],
        ["Scoring.QuestionN"] = ["Question {0}", "Frage {0}"],
        ["Scoring.Sheet"] = ["Sheet #{0}", "Bogen Nr. {0}"],
        ["Scoring.MarkCorrect"] = ["Mark correct", "Als richtig markieren"],
        ["Scoring.MarkIncorrect"] = ["Mark incorrect", "Als falsch markieren"],
        ["Scoring.Previous"] = ["Previous", "Zurück"],
        ["Scoring.Next"] = ["Next", "Weiter"],
        ["Scoring.SaveFailed"] = ["Failed to persist score: {0}", "Wertung konnte nicht gespeichert werden: {0}"],
        ["Sheet.Next"] = ["Next sheet", "Nächster Bogen"],
        ["Sheet.Take"] = ["Take sheet #{0} from the stack", "Bogen Nr. {0} aus dem Stapel nehmen"],
        ["Sheet.Start"] = ["Start this sheet", "Diesen Bogen beginnen"],
        ["Answer.Correct"] = ["Correct", "Richtig"],
        ["Answer.Incorrect"] = ["Incorrect", "Falsch"],
        ["Answer.Unanswered"] = ["Unanswered", "Offen"],
        ["Answer.UnansweredBig"] = ["— Unanswered —", "— Offen —"],

        // Overview and open answers
        ["Overview.Title"] = ["Answer Matrix Overview", "Übersicht der Antworten"],
        ["Overview.Practice"] = [
            "Practice only, nothing was saved. The page switches to the real round as soon as it starts.",
            "Nur Übung, nichts wurde gespeichert. Die Seite wechselt zur echten Runde, sobald sie startet."],
        ["Overview.Points"] = ["{0} / {1} Pts", "{0} / {1} Pkt."],
        ["Overview.Continue"] = ["Continue scoring or review", "Weiter werten oder prüfen"],
        ["Open.One"] = ["1 answer is still open.", "1 Antwort ist noch offen."],
        ["Open.Some"] = ["{0} answers are still open.", "{0} Antworten sind noch offen."],
        ["Open.Go"] = ["Go through open answers", "Offene Antworten durchgehen"],
        ["Open.None"] = [
            "All answers recorded. Tap a dot to correct one.",
            "Alle Antworten erfasst. Zum Korrigieren auf einen Punkt tippen."],

        // Practice round
        ["Practice.Team"] = ["Practice Team", "Übungsteam"],
        ["Practice.Q1.Category"] = ["Geography", "Geografie"],
        ["Practice.Q1.Text"] = ["What is the capital of Australia?", "Was ist die Hauptstadt von Australien?"],
        ["Practice.Q2.Category"] = ["Science", "Wissenschaft"],
        ["Practice.Q2.Text"] = ["Which planet is known as the red planet?", "Welcher Planet ist als der Rote Planet bekannt?"],
        ["Practice.Q3.Category"] = ["Music", "Musik"],
        ["Practice.Q3.Text"] = ["How many strings does a standard guitar have?", "Wie viele Saiten hat eine normale Gitarre?"],
        ["Practice.Q4.Category"] = ["History", "Geschichte"],
        ["Practice.Q4.Text"] = ["In which year did the Berlin Wall fall?", "In welchem Jahr fiel die Berliner Mauer?"],
        ["Practice.Q5.Category"] = ["Sports", "Sport"],
        ["Practice.Q5.Text"] = [
            "How many players does a football team have on the pitch?",
            "Wie viele Spieler hat eine Fußballmannschaft auf dem Platz?"],
    };

    private readonly int column = Math.Max(
        val1: 0,
        val2: Array.IndexOf(
            array: ScorerLanguages.Codes,
            value: language));

    #endregion Private Fields

    #region Public Indexers

    public string this[string key] => entries.TryGetValue(key, out var values)
        ? values[column]
        : key;

    #endregion Public Indexers

    #region Public Methods

    public string Format(string key, params object[] args)
    {
        return string.Format(
            provider: CultureInfo.InvariantCulture,
            format: this[key],
            args: args);
    }

    #endregion Public Methods
}
