using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The show/hide toggle's rules (#16 slice 5, ADR-007 §4), with no window.
/// </summary>
public sealed class WorkspaceToggleTests
{
    private const int Ready = 10_000;

    private static ActivationContext After(int requestTime, int? lastTransitionEnd = null) =>
        new(ShuttingDown: false, Resizing: false, Transitioning: false, requestTime, Ready, lastTransitionEnd);

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.Show)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.Restore)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Focus)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.Hide)]
    public void The_toggle_after_startup(WorkspacePresence presence, WorkspaceAction expected)
    {
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, After(Ready + 500)));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.Show)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.Restore)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Hide)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.Hide)]
    public void With_the_Settings_window_in_front_the_toggle_hides_the_drawer_behind_it(WorkspacePresence presence, WorkspaceAction expected)
    {
        // #386: Noto is in front when its Settings window is, so a shown drawer behind it is hidden, as from in front.
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, After(Ready + 500) with { CompanionInFront = true }));
    }

    [Fact]
    public void The_Settings_window_in_front_changes_nothing_but_the_toggle_on_a_shown_drawer_behind_it()
    {
        ActivationContext companion = After(Ready + 500) with { CompanionInFront = true };

        // A launch still brings the drawer forward and never hides it; a press during startup never hides.
        Assert.Equal(WorkspaceAction.Focus, WorkspaceToggle.Decide(WorkspaceRequest.Launch, WorkspacePresence.Background, companion));
        Assert.Equal(WorkspaceAction.Focus, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, WorkspacePresence.Background, After(Ready - 300) with { CompanionInFront = true }));

        // Dismissing hides a shown drawer wherever the foreground is, and a deactivation still needs its own conditions.
        Assert.Equal(WorkspaceAction.Hide, WorkspaceToggle.Decide(WorkspaceRequest.Dismiss, WorkspacePresence.Background, companion));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Deactivated, WorkspacePresence.Background, companion));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden, false, false)]
    [InlineData(WorkspacePresence.Minimized, false, false)]
    [InlineData(WorkspacePresence.Background, false, false)]
    [InlineData(WorkspacePresence.Foreground, false, true)]
    [InlineData(WorkspacePresence.Hidden, true, true)]
    [InlineData(WorkspacePresence.Background, true, true)]
    [InlineData(WorkspacePresence.Foreground, true, true)]
    public void Noto_is_in_front_when_the_drawer_or_the_Settings_window_is(WorkspacePresence drawer, bool settings, bool expected)
    {
        Assert.Equal(expected, WorkspaceToggle.NotoInFront(drawer, settings));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Minimized)]
    [InlineData(WorkspacePresence.Background)]
    [InlineData(WorkspacePresence.Foreground)]
    public void Nothing_happens_while_closing_resizing_or_mid_transition(WorkspacePresence presence)
    {
        ActivationContext ok = After(Ready + 500);

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, ok with { ShuttingDown = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, ok with { Resizing = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, ok with { Transitioning = true }));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.Show)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.Restore)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Focus)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.None)]
    public void A_press_made_during_startup_shows_but_never_hides(WorkspacePresence presence, WorkspaceAction expected)
    {
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, After(Ready - 300)));
    }

    [Fact]
    public void Dropped_is_the_coordinators_word_for_a_show_it_held_back_and_never_what_the_rules_decide()
    {
        // #304: a show dropped over an exclusive full-screen application (ADR-007) is told apart from None, which a
        // launch on a window already in front also gets, and where a caller's work still runs. The rules never say it.
        ActivationContext[] contexts =
        [
            After(Ready + 500),
            After(Ready - 300),
            After(Ready + 500) with { Hiding = true },
            After(Ready + 500) with { GenerationCurrent = true, ActivationLanded = true },
        ];

        foreach (WorkspaceRequest request in Enum.GetValues<WorkspaceRequest>())
        {
            foreach (WorkspacePresence presence in Enum.GetValues<WorkspacePresence>())
            {
                foreach (ActivationContext context in contexts)
                {
                    Assert.NotEqual(WorkspaceAction.Dropped, WorkspaceToggle.Decide(request, presence, context));
                }
            }
        }

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Launch, WorkspacePresence.Foreground, After(Ready + 500)));
        Assert.False(WorkspaceToggle.BringsForward(WorkspaceAction.Dropped));
    }

    [Fact]
    public void A_press_made_before_the_last_transition_ended_is_stale()
    {
        // Queued behind a hide that took 200 ms: replaying it would show the
        // window straight back.
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, WorkspacePresence.Hidden, After(Ready + 900, lastTransitionEnd: Ready + 1000)));
    }

    [Fact]
    public void A_press_made_after_the_last_transition_ended_is_handled()
    {
        Assert.Equal(WorkspaceAction.Show, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, WorkspacePresence.Hidden, After(Ready + 1001, lastTransitionEnd: Ready + 1000)));
    }

    [Fact]
    public void A_startup_burst_is_coalesced_into_one_bring_forward()
    {
        // Three presses queued while Noto was starting, delivered together
        // after OnLaunched returned. The first acts; the transition it ran
        // ends after all three were made, so the rest are stale.
        int[] burst = [Ready - 400, Ready - 250, Ready - 100];
        var actions = new List<WorkspaceAction>();
        int? lastEnd = null;
        WorkspacePresence presence = WorkspacePresence.Background;

        foreach (int press in burst)
        {
            WorkspaceAction action = WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, After(press, lastEnd));
            actions.Add(action);

            if (action != WorkspaceAction.None)
            {
                presence = WorkspacePresence.Foreground;
                lastEnd = Ready + 20;
            }
        }

        Assert.Equal([WorkspaceAction.Focus, WorkspaceAction.None, WorkspaceAction.None], actions);
    }

    // ------------------------------------------------ a second launch (A17)

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.Show)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.Restore)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Focus)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.None)]
    public void A_launch_shows_restores_or_brings_forward_and_never_hides(WorkspacePresence presence, WorkspaceAction expected)
    {
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, After(Ready + 500)));
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, After(Ready - 300)));
    }

    [Fact]
    public void Only_the_launch_differs_from_the_toggle_and_only_when_in_front()
    {
        foreach (WorkspacePresence presence in Enum.GetValues<WorkspacePresence>())
        {
            WorkspaceAction toggle = WorkspaceToggle.Decide(WorkspaceRequest.Toggle, presence, After(Ready + 500));
            WorkspaceAction launch = WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, After(Ready + 500));

            Assert.Equal(presence == WorkspacePresence.Foreground ? WorkspaceAction.None : toggle, launch);
        }
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Background)]
    public void A_launch_is_dropped_by_the_same_rules_as_the_toggle(WorkspacePresence presence)
    {
        ActivationContext ok = After(Ready + 500);

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, ok with { ShuttingDown = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, ok with { Resizing = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, ok with { Transitioning = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, After(Ready + 900, lastTransitionEnd: Ready + 1000)));
    }

    // ---------------------------------------- putting it away (slice 6)

    // ---------------------------------------------------------------- Slice 1.3: a hide in motion

    [Theory]
    [InlineData(WorkspaceRequest.Toggle)]
    [InlineData(WorkspaceRequest.Launch)]
    public void A_show_while_the_content_is_leaving_reverses_it_instead_of_being_dropped(WorkspaceRequest request)
    {
        // The window is still shown (foreground or behind) while it hides; a show is not dropped and not a second hide.
        foreach (WorkspacePresence presence in new[] { WorkspacePresence.Foreground, WorkspacePresence.Background })
        {
            Assert.Equal(WorkspaceAction.Reverse, WorkspaceToggle.Decide(request, presence, After(Ready + 500) with { Hiding = true }));
        }
    }

    [Fact]
    public void Activation_landing_back_while_hiding_reverses_too_and_a_stale_one_does_not()
    {
        ActivationContext hiding = After(Ready + 500) with { Hiding = true, GenerationCurrent = true, ActivationLanded = true };

        Assert.Equal(WorkspaceAction.Reverse, WorkspaceToggle.Decide(WorkspaceRequest.Activated, WorkspacePresence.Foreground, hiding));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, WorkspacePresence.Foreground, hiding with { GenerationCurrent = false }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, WorkspacePresence.Foreground, hiding with { ActivationLanded = false }));
    }

    [Theory]
    [InlineData(WorkspaceRequest.Dismiss)]
    [InlineData(WorkspaceRequest.Deactivated)]
    public void A_hide_while_already_hiding_does_nothing(WorkspaceRequest request)
    {
        ActivationContext hiding = After(Ready + 500) with { Hiding = true, GenerationCurrent = true, HideOnDeactivation = true };

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(request, WorkspacePresence.Foreground, hiding));
    }

    [Fact]
    public void A_reversal_brings_noto_forward_and_still_obeys_closing_resizing_and_stale_requests()
    {
        ActivationContext hiding = After(Ready + 500) with { Hiding = true };

        Assert.True(WorkspaceToggle.BringsForward(WorkspaceAction.Reverse));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, WorkspacePresence.Foreground, hiding with { ShuttingDown = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, WorkspacePresence.Foreground, hiding with { Resizing = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Toggle, WorkspacePresence.Foreground, After(Ready + 500, lastTransitionEnd: Ready + 600) with { Hiding = true }));
    }

    [Fact]
    public void Every_request_presence_and_hiding_combination_keeps_the_motion_invariants()
    {
        // Exhaustive over request x presence x hiding x the activation flags (Slice 1.3 audit): never hide twice,
        // never reverse what is not hiding, never reverse a window already hidden (it would stay lost), and a show
        // while hiding is never dropped.
        foreach (WorkspaceRequest request in Enum.GetValues<WorkspaceRequest>())
        {
            foreach (WorkspacePresence presence in Enum.GetValues<WorkspacePresence>())
            {
                foreach (bool hiding in new[] { false, true })
                {
                    foreach (bool current in new[] { false, true })
                    {
                        foreach (bool landed in new[] { false, true })
                        {
                            ActivationContext context = After(Ready + 500) with
                            {
                                Hiding = hiding,
                                GenerationCurrent = current,
                                ActivationLanded = landed,
                                HideOnDeactivation = true,
                            };
                            WorkspaceAction action = WorkspaceToggle.Decide(request, presence, context);
                            string at = $"{request} {presence} hiding={hiding} current={current} landed={landed}: {action}";

                            bool inMotion = hiding && presence != WorkspacePresence.Hidden;

                            Assert.True(!(inMotion && action == WorkspaceAction.Hide), at);                       // never a second hide
                            Assert.True(action != WorkspaceAction.Reverse || inMotion, at);                        // only a hide in motion reverses
                            Assert.True(!(presence == WorkspacePresence.Hidden && action == WorkspaceAction.Hide), at);

                            if (inMotion && request is WorkspaceRequest.Toggle or WorkspaceRequest.Launch)
                            {
                                Assert.True(action == WorkspaceAction.Reverse, at);                               // never dropped
                            }

                            if (hiding && presence == WorkspacePresence.Hidden)
                            {
                                Assert.Equal(WorkspaceToggle.Decide(request, presence, context with { Hiding = false }), action);
                            }
                        }
                    }
                }
            }
        }
    }

    private static ActivationContext Ready_(bool hideOnDeactivation, bool current = true, bool landed = true) =>
        After(Ready + 500) with { HideOnDeactivation = hideOnDeactivation, GenerationCurrent = current, ActivationLanded = landed };

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.None)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.None)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Hide)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.Hide)]
    public void A_dismissal_hides_a_shown_window_and_never_shows_one(WorkspacePresence presence, WorkspaceAction expected)
    {
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Dismiss, presence, Ready_(hideOnDeactivation: false)));
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Dismiss, presence, Ready_(hideOnDeactivation: true)));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.None)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.None)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Hide)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.Hide)]
    public void A_current_deactivation_hides_a_shown_window(WorkspacePresence presence, WorkspaceAction expected)
    {
        // Foreground: Windows reports that activation is leaving before the
        // foreground has visibly changed — the shell-launch race (PR #92).
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Deactivated, presence, Ready_(hideOnDeactivation: true)));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Minimized)]
    [InlineData(WorkspacePresence.Background)]
    [InlineData(WorkspacePresence.Foreground)]
    public void A_stale_deactivation_does_nothing(WorkspacePresence presence)
    {
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Deactivated, presence, Ready_(hideOnDeactivation: true, current: false)));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Minimized)]
    [InlineData(WorkspacePresence.Background)]
    [InlineData(WorkspacePresence.Foreground)]
    public void A_deactivation_does_nothing_when_pinned_or_switched_off(WorkspacePresence presence)
    {
        // HideOnDeactivation is false when the setting is off or the
        // workspace is pinned: the coordinator passes setting && !pinned.
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Deactivated, presence, Ready_(hideOnDeactivation: false)));
    }

    [Theory]
    [InlineData(WorkspaceRequest.Dismiss, WorkspacePresence.Foreground)]
    [InlineData(WorkspaceRequest.Deactivated, WorkspacePresence.Background)]
    public void Nothing_is_put_away_during_startup(WorkspaceRequest request, WorkspacePresence presence)
    {
        ActivationContext starting = After(Ready - 300) with { HideOnDeactivation = true, GenerationCurrent = true };

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(request, presence, starting));
    }

    [Theory]
    [InlineData(WorkspaceRequest.Dismiss, WorkspacePresence.Foreground)]
    [InlineData(WorkspaceRequest.Deactivated, WorkspacePresence.Background)]
    public void Putting_it_away_follows_the_same_drop_rules(WorkspaceRequest request, WorkspacePresence presence)
    {
        ActivationContext ok = Ready_(hideOnDeactivation: true);

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(request, presence, ok with { ShuttingDown = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(request, presence, ok with { Resizing = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(request, presence, ok with { Transitioning = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(request, presence, After(Ready + 900, lastTransitionEnd: Ready + 1000) with { HideOnDeactivation = true, GenerationCurrent = true }));
    }

    [Theory]
    [InlineData(WorkspaceRequest.Dismiss)]
    [InlineData(WorkspaceRequest.Deactivated)]
    public void Putting_it_away_never_shows_restores_or_focuses(WorkspaceRequest request)
    {
        foreach (WorkspacePresence presence in Enum.GetValues<WorkspacePresence>())
        {
            foreach (bool allowed in new[] { true, false })
            {
                foreach (bool current in new[] { true, false })
                {
                    WorkspaceAction action = WorkspaceToggle.Decide(request, presence, Ready_(allowed, current));

                    Assert.Contains(action, new[] { WorkspaceAction.None, WorkspaceAction.Hide });
                }
            }
        }
    }

    // ---------------------------------------- reconciling activation (slice 6)

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.Show)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.Restore)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.None)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.None)]
    public void Activation_of_a_hidden_or_minimized_window_shows_it_and_leaves_a_shown_one(WorkspacePresence presence, WorkspaceAction expected)
    {
        foreach (bool allowed in new[] { true, false })
        {
            // Pin and the setting govern putting it away, not reconciliation.
            Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Activated, presence, Ready_(hideOnDeactivation: allowed)));
        }
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Minimized)]
    [InlineData(WorkspacePresence.Background)]
    [InlineData(WorkspacePresence.Foreground)]
    public void A_stale_activation_does_nothing(WorkspacePresence presence)
    {
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, presence, Ready_(hideOnDeactivation: true, current: false)));
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Minimized)]
    public void Activation_never_resurrects_a_closing_window_and_waits_out_a_transition(WorkspacePresence presence)
    {
        ActivationContext ok = Ready_(hideOnDeactivation: true);

        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, presence, ok with { ShuttingDown = true }));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, presence, ok with { Transitioning = true }));
    }

    [Fact]
    public void Activation_is_not_dropped_by_time_only_by_its_generation()
    {
        // Made before the last transition ended, but still current: a hidden
        // active window is invalid however the timing fell.
        ActivationContext older = After(Ready + 900, lastTransitionEnd: Ready + 1000) with { GenerationCurrent = true, ActivationLanded = true };

        Assert.Equal(WorkspaceAction.Show, WorkspaceToggle.Decide(WorkspaceRequest.Activated, WorkspacePresence.Hidden, older));
    }

    [Fact]
    public void Activation_during_startup_follows_the_launch_rules()
    {
        ActivationContext starting = After(Ready - 300) with { GenerationCurrent = true, ActivationLanded = true };

        Assert.Equal(WorkspaceAction.Show, WorkspaceToggle.Decide(WorkspaceRequest.Activated, WorkspacePresence.Hidden, starting));
        Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, WorkspacePresence.Foreground, starting));
    }

    [Fact]
    public void Activation_never_hides_or_focuses()
    {
        foreach (WorkspacePresence presence in Enum.GetValues<WorkspacePresence>())
        {
            foreach (bool current in new[] { true, false })
            {
                foreach (bool landed in new[] { true, false })
                {
                    WorkspaceAction action = WorkspaceToggle.Decide(WorkspaceRequest.Activated, presence, Ready_(hideOnDeactivation: true, current, landed));

                    Assert.Contains(action, new[] { WorkspaceAction.None, WorkspaceAction.Show, WorkspaceAction.Restore });
                }
            }
        }
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden)]
    [InlineData(WorkspacePresence.Minimized)]
    [InlineData(WorkspacePresence.Background)]
    [InlineData(WorkspacePresence.Foreground)]
    public void An_activation_that_did_not_land_changes_nothing(WorkspacePresence presence)
    {
        // A background activation after another process's refused foreground
        // request: Noto was not the foreground window at the message.
        foreach (bool allowed in new[] { true, false })
        {
            Assert.Equal(WorkspaceAction.None, WorkspaceToggle.Decide(WorkspaceRequest.Activated, presence, Ready_(hideOnDeactivation: allowed, landed: false)));
        }
    }

    [Fact]
    public void Landing_matters_only_to_activation()
    {
        foreach (WorkspaceRequest request in new[] { WorkspaceRequest.Toggle, WorkspaceRequest.Launch, WorkspaceRequest.Dismiss, WorkspaceRequest.Deactivated })
        {
            foreach (WorkspacePresence presence in Enum.GetValues<WorkspacePresence>())
            {
                Assert.Equal(
                    WorkspaceToggle.Decide(request, presence, Ready_(hideOnDeactivation: true, landed: true)),
                    WorkspaceToggle.Decide(request, presence, Ready_(hideOnDeactivation: true, landed: false)));
            }
        }
    }

    [Theory]
    [InlineData(WorkspacePresence.Hidden, WorkspaceAction.Show)]
    [InlineData(WorkspacePresence.Minimized, WorkspaceAction.Restore)]
    [InlineData(WorkspacePresence.Background, WorkspaceAction.Focus)]
    [InlineData(WorkspacePresence.Foreground, WorkspaceAction.None)]
    public void The_hide_on_deactivation_switch_changes_nothing_for_a_launch(WorkspacePresence presence, WorkspaceAction expected)
    {
        // A17's launch contract is untouched by slice 6.
        Assert.Equal(expected, WorkspaceToggle.Decide(WorkspaceRequest.Launch, presence, Ready_(hideOnDeactivation: true)));
    }

    [Theory]
    [InlineData(5, 6, true)]
    [InlineData(6, 5, false)]
    [InlineData(5, 5, false)]
    [InlineData(int.MaxValue, int.MinValue, true)] // the clock wrapped between the two
    [InlineData(int.MinValue, int.MaxValue, false)]
    public void Tick_order_survives_the_clock_wrapping(int time, int reference, bool before)
    {
        Assert.Equal(before, WorkspaceToggle.IsBefore(time, reference));
    }
}
