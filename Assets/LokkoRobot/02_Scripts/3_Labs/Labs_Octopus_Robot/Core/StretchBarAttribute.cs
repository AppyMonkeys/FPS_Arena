using System;
using System.Diagnostics;

namespace Octo.Robot
{
    /// <summary>How a <see cref="StretchBarAttribute"/> setting moves the value it stretches.</summary>
    public enum StretchBy
    {
        /// <summary>It adds to it: the value as it is now, plus the setting.</summary>
        Adding = 0,

        /// <summary>It stretches it by a percentage: the value as it is now, times 1 plus the setting over 100.</summary>
        Percent = 1
    }

    /// <summary>
    /// For the Inspector: a number setting that changes some other value gets a bar under it, stretching from that value as
    /// it is now to where the setting takes it, so both read at a glance ("Now 50° → Gliding 58°"). The bar runs from 0 to
    /// where the most the setting can be would take it: grey up to the value as it is now, in colour for the stretch the
    /// setting adds. Click or drag along the bar to set the setting. Drawn by StretchBarAttributeDrawer, an Odin drawer in
    /// the Editor folder; on a float field.
    /// <para>
    /// The value as it is now comes from <see cref="Now"/>, a member of the object shown (or an Odin "@" expression), which
    /// may look it up in the open scenes: NaN when it can't be found, and then the bar shows the stretch on its own. Left out
    /// of player builds.
    /// </para>
    /// </summary>
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    [Conditional("UNITY_EDITOR")]
    public sealed class StretchBarAttribute : Attribute
    {
        /// <param name="__now">The member giving the value the setting changes, as it is now (NaN when not known).</param>
        /// <param name="__by">Whether the setting adds to that value or stretches it by a percentage.</param>
        /// <param name="__most">The most the setting can be: where the bar ends.</param>
        public StretchBarAttribute(string __now, StretchBy __by, float __most)
        {
            Now = __now;
            By = __by;
            Most = __most;
        }

        /// <summary>The member giving the value the setting changes, as it is now: NaN when it is not known.</summary>
        public string Now { get; }

        /// <summary>Whether the setting adds to that value or stretches it by a percentage.</summary>
        public StretchBy By { get; }

        /// <summary>The most the setting can be: where the bar ends.</summary>
        public float Most { get; }

        /// <summary>Written after the numbers on the bar, such as " m" or "°".</summary>
        public string Unit = "";

        /// <summary>The word before the value as it is now.</summary>
        public string NowLabel = "Now";

        /// <summary>The word before where the setting takes it.</summary>
        public string StretchedLabel = "Stretched";

        /// <summary>The colour of the stretch, as #RRGGBB.</summary>
        public string Colour = "#9FD8FF";

        /// <summary>Clicking or dragging on the bar sets the setting in steps of this; 0 for no steps.</summary>
        public float Step;

        /// <summary>Where the value as it is now is read from, for the bar's tooltip.</summary>
        public string NowFrom = "";
    }
}
