using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using AutoEcole.Application;
using CommunityToolkit.Mvvm.Input;

namespace AutoEcole.Desktop
{
    /// <summary>
    /// What the signed-in role may do, in one place. In XAML, <c>local:Gate.Requires="finance.write"</c> hides an element
    /// for a role without that permission ("a|b": any one of them). In code, <see cref="Allows"/> answers the same question
    /// and <see cref="Command"/> makes a command that does nothing without the permission, so a hidden button cannot be
    /// reached another way. <see cref="Grant"/> is called at sign-in.
    /// </summary>
    public static class Gate
    {
        public static readonly DependencyProperty RequiresProperty = DependencyProperty.RegisterAttached(
            "Requires", typeof(string), typeof(Gate), new PropertyMetadata(null, OnRequiresChanged));

        private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
            "State", typeof(HiddenState), typeof(Gate), new PropertyMetadata(null));

        private static readonly List<WeakReference<FrameworkElement>> Elements = new List<WeakReference<FrameworkElement>>();
        private static UserSession? _session;

        public static UserSession? Session => _session;

        public static string GetRequires(DependencyObject element)
        {
            return (string)element.GetValue(RequiresProperty);
        }

        public static void SetRequires(DependencyObject element, string value)
        {
            element.SetValue(RequiresProperty, value);
        }

        public static void Grant(UserSession? session)
        {
            _session = session;
            Elements.RemoveAll(reference => !reference.TryGetTarget(out _));
            foreach (var reference in Elements.ToList())
            {
                if (reference.TryGetTarget(out var element))
                {
                    Apply(element);
                }
            }
        }

        /// <summary>True when the signed-in role has one of the permissions, written "a" or "a|b".</summary>
        public static bool Allows(string permissions)
        {
            if (_session == null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(permissions))
            {
                return true;
            }

            return permissions.Split('|').Any(permission => _session.Has(permission.Trim()));
        }

        /// <summary>A command that runs <paramref name="action"/> only for a role with <paramref name="permissions"/>.</summary>
        public static RelayCommand Command(string permissions, Action action)
        {
            return new RelayCommand(() =>
            {
                if (Allows(permissions))
                {
                    action();
                }
            });
        }

        private static void OnRequiresChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(sender is FrameworkElement element))
            {
                return;
            }

            if (Elements.Count >= 512)
            {
                // Rows of lists come and go: forget the ones already collected.
                Elements.RemoveAll(reference => !reference.TryGetTarget(out _));
            }

            Elements.Add(new WeakReference<FrameworkElement>(element));
            Apply(element);

            // A Visibility binding written after Gate.Requires in XAML is set later; it is taken over once loaded.
            element.Loaded -= Element_Loaded;
            element.Loaded += Element_Loaded;
        }

        private static void Element_Loaded(object sender, RoutedEventArgs e)
        {
            Apply((FrameworkElement)sender);
        }

        /// <summary>
        /// Hides a denied element with a local Collapsed and keeps what was there (a value or a binding) to put back once
        /// allowed, so a gate can sit on an element whose Visibility is already bound.
        /// </summary>
        private static void Apply(FrameworkElement element)
        {
            var state = (HiddenState?)element.GetValue(StateProperty);
            if (!Allows(GetRequires(element)))
            {
                var local = element.ReadLocalValue(UIElement.VisibilityProperty);
                var alreadyHidden = state != null && local is Visibility visibility && visibility == Visibility.Collapsed;
                if (!alreadyHidden)
                {
                    element.SetValue(StateProperty, new HiddenState(local is BindingExpressionBase expression ? expression.ParentBindingBase : local));
                    element.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
                }

                return;
            }

            if (state == null)
            {
                return;
            }

            element.ClearValue(StateProperty);
            if (state.Saved is BindingBase binding)
            {
                element.SetBinding(UIElement.VisibilityProperty, binding);
            }
            else if (state.Saved == DependencyProperty.UnsetValue)
            {
                element.ClearValue(UIElement.VisibilityProperty);
            }
            else
            {
                element.SetValue(UIElement.VisibilityProperty, state.Saved);
            }
        }

        private sealed class HiddenState
        {
            public HiddenState(object saved)
            {
                Saved = saved;
            }

            public object Saved { get; }
        }
    }
}
