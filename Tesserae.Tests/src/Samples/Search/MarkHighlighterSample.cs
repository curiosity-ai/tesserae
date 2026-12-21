using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Tesserae.Signals;
using Transpose.Signals;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Search, Order = 60, Icon = UIcons.HighlighterLine, Description = "Mark keyword matches inside rendered content")]
    public class MarkHighlighterSample : IComponent, ISample
    {
        private readonly IComponent _content;

        private readonly State<IReadOnlyList<MarkedMatch>> _matches      = new State<IReadOnlyList<MarkedMatch>>(Array.Empty<MarkedMatch>());
        private readonly State<int>                         _currentMatch = new State<int>(0);
        private          string                             _currentTerm  = "";
        private          HTMLElement                        _searchRoot;

        private CheckBox _wholeWord;
        private CheckBox _separateWords;
        private CheckBox _acrossElements;
        private CheckBox _wildcards;
        private CheckBox _useElements;

        private CancellationTokenSource _searchCTS;

        public MarkHighlighterSample()
        {
            var document = VStack().WS().Children(
                TextBlock("The Tesserae toolkit").MediumPlus().SemiBold(),
                TextBlock("Tesserae is a UI toolkit for building web applications in C#. A Tesserae application composes components, and each component renders plain DOM elements.").PT(8),
                TextBlock("Highlighting works across element boundaries too: this paragraph mentions the toolkit, the toolkit's components, and the café down the street - searching for 'cafe' finds the accented spelling as well.").PT(8),
                Raw(SplitPhraseParagraph()).PT(8),
                TextBlock("Justified documents carry soft hyphens: this docu­ment only matches 'document' when joiners are ignored.").PT(8),
                TextBlock("Repeated words are all found: toolkit, toolkit, toolkit.").PT(8));

            _searchRoot = document.Render();

            var matchSummary = TextBlock(() => MatchSummary()).TextCenter().NoWrap().W(80);

            var previous = Button().SetIcon(UIcons.AngleLeft).Id("mark-highlighter-previous").OnClick(() => FocusMatch(_currentMatch.Value - 1));
            var next     = Button().SetIcon(UIcons.AngleRight).Id("mark-highlighter-next").OnClick(() => FocusMatch(_currentMatch.Value + 1));

            var searchBox = SearchBox("Find in document...").SearchAsYouType().OnSearch((sb, term) =>
            {
                _currentTerm = term;
                DoSearchAsync().FireAndForget();
            });

            _wholeWord      = CheckBox("Whole word").Id("mark-highlighter-whole-word").OnChange((s, e) => DoSearchAsync().FireAndForget());
            _separateWords  = CheckBox("Separate words").Id("mark-highlighter-separate-words").OnChange((s, e) => DoSearchAsync().FireAndForget());
            _acrossElements = CheckBox("Across elements").Id("mark-highlighter-across-elements").OnChange((s, e) => DoSearchAsync().FireAndForget());
            _wildcards      = CheckBox("Wildcards (* ?)").Id("mark-highlighter-wildcards").OnChange((s, e) => DoSearchAsync().FireAndForget());
            _useElements    = CheckBox("Use mark elements").Id("mark-highlighter-use-elements").OnChange((s, e) => DoSearchAsync().FireAndForget());

            var backendNote = TextBlock(MarkHighlighter.IsHighlightApiSupported
                ? "This browser supports the CSS Custom Highlight API - matches are painted through CSS.highlights with no DOM mutation, unless 'Use mark elements' forces the classic wrappers."
                : "This browser has no CSS Custom Highlight API - matches are wrapped in mark elements.").XSmall();

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(MarkHighlighterSample), UIcons.HighlighterLine, "A helper to mark keyword matches in the DOM")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    TextBlock("MarkHighlighter marks every occurrence of a keyword inside a DOM subtree by wrapping the matching text in mark elements - same-origin iframes included - and unmarks them again by unwrapping. Matching is case-insensitive, folds diacritics (searching 'cafe' finds 'café'), and merges whitespace runs. MarkOptions adds whole-word boundaries, per-word matching, wildcards, joiner folding, a minimum keyword length, and matching across element boundaries."),
                    TextBlock("MarkAsync marks and reports each mark element through a callback; UnmarkAsync removes all marks; FocusResult moves the focused-match highlight between them. Passes on the same root are serialized, so calling on every keystroke is safe. RegExpCreator builds the underlying regular expression and DOMIterator walks the subtree; both are usable on their own."))).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                    SampleSubTitle("Find in document"),
                    TextBlock("Type in the box below to mark matches in the text; use the arrows to move the focused match. The soft-hyphen paragraph is matched with IgnoreJoiners, which this demo always enables; try 'web applications' with and without 'Across elements', or 'tool*' with wildcards."),
                    HStack().AlignItemsCenter().PT(8).Children(searchBox.W(250), previous.PL(8), matchSummary, next),
                    HStack().AlignItemsCenter().PT(8).Children(_wholeWord, _separateWords.PL(12), _acrossElements.PL(12), _wildcards.PL(12), _useElements.PL(12)),
                    backendNote.PT(8),
                    Raw(_searchRoot).PT(16)
                )).SetTitle("Usage")))
               .SeeAlso(typeof(SearchBoxSample), typeof(OmniResultSample), typeof(SearchableListSample));
        }

        private static HTMLElement SplitPhraseParagraph()
        {
            var p = document.createElement("p");
            p.innerHTML = "Cross-element matching: with 'Across elements' on, searching for 'web applications' also finds <strong>web</strong> applications split by inline tags.";
            return p;
        }

        private MarkOptions BuildOptions() => new MarkOptions
        {
            WholeWord          = _wholeWord.IsChecked,
            SeparateWordSearch = _separateWords.IsChecked,
            AcrossElements     = _acrossElements.IsChecked,
            Wildcards          = _wildcards.IsChecked,
            IgnoreJoiners      = true,
            UseHighlightApi    = _useElements.IsChecked ? false : (bool?)null
        };

        private async Task DoSearchAsync()
        {
            _searchCTS?.Cancel();
            _searchCTS = new CancellationTokenSource();

            var found = new List<MarkedMatch>();

            _matches.Value      = Array.Empty<MarkedMatch>();
            _currentMatch.Value = 0;
            await MarkHighlighter.UnmarkAsync(_searchRoot, cancellationToken: _searchCTS.Token);

            if (!string.IsNullOrWhiteSpace(_currentTerm))
            {
                await MarkHighlighter.MarkAsync(_searchRoot, _currentTerm, BuildOptions(), match => found.Add(match), _searchCTS.Token);
            }

            if (found.Count > 0)
            {
                MarkHighlighter.FocusResult(_searchRoot, found[0], scrollIntoViewIfNeeded: false);
            }
            _matches.Value = found;
        }

        private void FocusMatch(int index)
        {
            var matches = _matches.Value;
            if (matches.Count == 0) return;

            _currentMatch.Value = Math.Max(0, Math.Min(index, matches.Count - 1));
            MarkHighlighter.FocusResult(_searchRoot, matches[_currentMatch.Value], scrollIntoViewIfNeeded: true);
        }

        private string MatchSummary()
        {
            switch (_matches.Value.Count)
            {
                case 0:  return "no matches";
                case 1:  return "1 match";
                default: return (_currentMatch.Value + 1) + " / " + _matches.Value.Count;
            }
        }

        public HTMLElement Render() => _content.Render();
    }
}
