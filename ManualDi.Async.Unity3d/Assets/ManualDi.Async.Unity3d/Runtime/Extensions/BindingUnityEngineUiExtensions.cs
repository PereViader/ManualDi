#if USING_PACKAGE_UNITYENGINE_UI
using System;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ManualDi.Async.Unity3d
{
    public static class BindingUnityEngineUiExtensions
    {
        public static Binding<TConcrete> LinkButtonOnClick<TConcrete>(
            this Binding<TConcrete> binding,
            Button button,
            Action<TConcrete, IDiContainer> onClick
            )
            where TConcrete : class
        {
            binding.Inject((o, c) =>
            {
                var to = (TConcrete)o;
                UnityAction action = () => onClick.Invoke(to, c);
                (button.onClick ??= new Button.ButtonClickedEvent()).AddListener(action);
                
                c.QueueDispose(() =>
                {
                    if (button != null)
                    {
                        button.onClick?.RemoveListener(action);
                    }
                });
            });
            return binding;
        }
        
        public static Binding<TConcrete> LinkToggleOnValueChanged<TConcrete>(
            this Binding<TConcrete> binding,
            Toggle toggle,
            Action<TConcrete, IDiContainer, bool> onValueChanged
        )
            where TConcrete : class
        {
            binding.Inject((o, c) =>
            {
                var to = (TConcrete)o;
                UnityAction<bool> action = v => onValueChanged.Invoke(to, c, v);
                (toggle.onValueChanged ??= new Toggle.ToggleEvent()).AddListener(action);
                
                c.QueueDispose(() =>
                {
                    if (toggle != null)
                    {
                        toggle.onValueChanged?.RemoveListener(action);
                    }
                });
            });
            return binding;
        }
        
        public static Binding<TConcrete> LinkSliderOnValueChanged<TConcrete>(
            this Binding<TConcrete> binding,
            Slider slider,
            Action<TConcrete, IDiContainer, float> onValueChanged
        )
            where TConcrete : class
        {
            binding.Inject((o, c) =>
            {
                var to = (TConcrete)o;
                UnityAction<float> action = v => onValueChanged.Invoke(to, c, v);
                (slider.onValueChanged ??= new Slider.SliderEvent()).AddListener(action);
                
                c.QueueDispose(() =>
                {
                    if (slider != null)
                    {
                        slider.onValueChanged?.RemoveListener(action);
                    }
                });
            });
            return binding;
        }
    }
}
#endif
