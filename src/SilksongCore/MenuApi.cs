using System;
using System.Collections.Generic;

namespace SilksongCore
{
    /// <summary>
    /// One row in the shared menu. Pages build rows; the host draws and drives
    /// them. Read-only rows are informational (progress numbers, area lists).
    /// </summary>
    public abstract class MenuRow
    {
        protected MenuRow(string name, string description)
        {
            Name = name;
            Description = description;
        }

        public string Name { get; }

        public string Description { get; }

        public virtual bool SupportsToggle => true;

        public virtual bool ReadOnly => false;

        public virtual string Value => null;

        public abstract bool IsOn { get; }

        public abstract void ToggleOnOff();

        public abstract void Adjust(int direction);

        public virtual void Activate()
        {
            Adjust(1);
        }

        public abstract void Reset();
    }

    public sealed class InfoRow : MenuRow
    {
        private readonly string _value;

        public InfoRow(string name, string description = "", string value = null)
            : base(name, description)
        {
            _value = value;
        }

        public override bool SupportsToggle => false;

        public override bool ReadOnly => true;

        public override string Value => _value;

        public override bool IsOn => false;

        public override void ToggleOnOff()
        {
        }

        public override void Adjust(int direction)
        {
        }

        public override void Activate()
        {
        }

        public override void Reset()
        {
        }
    }

    public sealed class MenuPage
    {
        public MenuPage(string title, Func<List<MenuRow>> build)
        {
            Title = title;
            Build = build;
        }

        public string Title { get; }

        public Func<List<MenuRow>> Build { get; }
    }

    /// <summary>Plugins register pages; the host renders them as tabs.</summary>
    public static class MenuRegistry
    {
        private static readonly List<MenuPage> Registered = new List<MenuPage>();

        public static void Register(MenuPage page)
        {
            if (page == null)
            {
                return;
            }

            Registered.Add(page);
            CoreLog.Info?.Invoke($"Menu: page '{page.Title}' registered");
        }

        public static IReadOnlyList<MenuPage> Pages => Registered;
    }
}
