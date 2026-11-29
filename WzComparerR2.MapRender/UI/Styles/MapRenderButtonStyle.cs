using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Data;
using EmptyKeys.UserInterface.Themes;
using EmptyKeys.UserInterface.Media.Imaging;
using MRes = WzComparerR2.MapRender.Properties.Resources;

namespace WzComparerR2.MapRender.UI.Styles
{
    enum ButtonStyle
    {
        WorldMap_Close,
        WorldMap_GoToCurrentMap,
        WorldMap_GoToUpperWorldMap,
        WorldMap_Navigation,
        WorldMap_BookMark,
        WorldMap_Search,
        WorldMap_NavigationStart,
        WorldMap_Teleport,
        WorldMap_PremiumTeleport1,
        MiniMap_Small,
        MiniMap_Big,
        MiniMap_Min,
        MiniMap_Max,
        MiniMap_Filter,
        MiniMap_Npc,
        MiniMap_Navigation,
        MiniMap_Map,
        MiniMap_Town,
    }

    static class MapRenderButtonStyle
    {
        public static Style CreateMapRenderButtonStyle()
        {
            var style = ImageButtonStyle.CreateImageButtonStyle();

            //btnOK
            var trigger = new Trigger()
            {
                Property = UIElement.NameProperty,
                Value = "OK"
            };
            trigger.Setters.AddRange(GetMapRenderButtonSetters("OK"));
            style.Triggers.Add(trigger);
            //btnYes
            trigger = new Trigger()
            {
                Property = UIElement.NameProperty,
                Value = "Yes"
            };
            trigger.Setters.AddRange(GetMapRenderButtonSetters("Yes"));
            style.Triggers.Add(trigger);
            //btnNo
            trigger = new Trigger()
            {
                Property = UIElement.NameProperty,
                Value = "No"
            };
            trigger.Setters.AddRange(GetMapRenderButtonSetters("No"));
            style.Triggers.Add(trigger);
            //btnCancel
            trigger = new Trigger()
            {
                Property = UIElement.NameProperty,
                Value = "Cancel"
            };
            trigger.Setters.AddRange(GetMapRenderButtonSetters("Cancel"));
            style.Triggers.Add(trigger);
            //btnClose
            trigger = new Trigger()
            {
                Property = UIElement.NameProperty,
                Value = "Close"
            };
            trigger.Setters.AddRange(GetMapRenderButtonSetters("Close"));
            style.Triggers.Add(trigger);

            return style;
        }

        public static Setter[] GetMapRenderButtonSetters(string name)
        {
            switch (name)
            {
                case "OK":
                case "Yes":
                    return CreateButtonSetters(42, 16,
                        nameof(MRes.Basic_img_BtOK4_normal_0),
                        nameof(MRes.Basic_img_BtOK4_mouseOver_0),
                        nameof(MRes.Basic_img_BtOK4_pressed_0),
                        nameof(MRes.Basic_img_BtOK4_disabled_0));

                case "No":
                    return CreateButtonSetters(42, 16,
                        nameof(MRes.Basic_img_BtNo3_normal_0),
                        nameof(MRes.Basic_img_BtNo3_mouseOver_0),
                        nameof(MRes.Basic_img_BtNo3_pressed_0),
                        nameof(MRes.Basic_img_BtNo3_disabled_0));

                case "Cancel":
                    return CreateButtonSetters(42, 16,
                        nameof(MRes.Basic_img_BtCancel4_normal_0),
                        nameof(MRes.Basic_img_BtCancel4_mouseOver_0),
                        nameof(MRes.Basic_img_BtCancel4_pressed_0),
                        nameof(MRes.Basic_img_BtCancel4_disabled_0));

                case "Close":
                    return CreateButtonSetters(13, 13,
                         nameof(MRes.Basic_img_BtClose3_normal_0),
                         nameof(MRes.Basic_img_BtClose3_mouseOver_0),
                         nameof(MRes.Basic_img_BtClose3_pressed_0),
                         nameof(MRes.Basic_img_BtClose3_disabled_0));

                default:
                    return null;
            }
        }

        public static ImageButton Create(ButtonStyle item)
        {
            switch (item)
            {
                case ButtonStyle.WorldMap_BookMark:
                    return CreateWorldMapButton("bookMark");
                case ButtonStyle.WorldMap_Close:
                    return CreateWorldMapButton("close");
                case ButtonStyle.WorldMap_GoToCurrentMap:
                    return CreateWorldMapButton("goToCurrentMap");
                case ButtonStyle.WorldMap_GoToUpperWorldMap:
                    return CreateWorldMapButton("goToUpperWorldMap");
                case ButtonStyle.WorldMap_Navigation:
                    return CreateWorldMapButton("navigation");
                case ButtonStyle.WorldMap_Search:
                    return CreateWorldMapButton("search");
                case ButtonStyle.WorldMap_NavigationStart:
                    return CreateWorldMapInfoButton("navigationStart");
                case ButtonStyle.WorldMap_Teleport:
                    return CreateWorldMapInfoButton("teleport");
                case ButtonStyle.WorldMap_PremiumTeleport1:
                    return CreateWorldMapInfoButton("premiumTeleport1");
                case ButtonStyle.MiniMap_Small:
                    return CreateMiniMapButton("button_small");
                case ButtonStyle.MiniMap_Big:
                    return CreateMiniMapButton("button_big");
                case ButtonStyle.MiniMap_Min:
                    return CreateMiniMapButton("button_min");
                case ButtonStyle.MiniMap_Max:
                    return CreateMiniMapButton("button_max");
                case ButtonStyle.MiniMap_Filter:
                    return CreateMiniMapButton("BtFilter");
                case ButtonStyle.MiniMap_Npc:
                    return CreateMiniMapButton("BtNpc");
                case ButtonStyle.MiniMap_Navigation:
                    return CreateMiniMapButton("BtNavigation");
                case ButtonStyle.MiniMap_Map:
                    return CreateMiniMapButton("BtMap");
                case ButtonStyle.MiniMap_Town:
                    return CreateMiniMapButton("BtTown");
                default:
                    throw new ArgumentOutOfRangeException(nameof(item));
            }
        }

        public static TooltipImageButton CreateTooltipImageButton(ButtonStyle item)
        {
            var source = Create(item);
            var normal = source.ImageNormal;
            var hover = source.ImageHover;
            var pressed = source.ImagePressed;
            var button = new TooltipImageButton
            {
                Style = source.Style,
                ClickMode = source.ClickMode,
                Width = source.Width,
                Height = source.Height,
                ImageNormal = normal,
                ImageHover = hover,
                ImagePressed = pressed,
                ImageDisabled = source.ImageDisabled,
            };
            button.Style.TargetType = typeof(TooltipImageButton);
            return button;
        }

        private static ImageButton CreateWorldMapButton(string name)
        {
            const string assetPrefix = "UIMap_img_WorldMap_button_";
            string assetName = assetPrefix + name;
            return CreateImageButton(assetName + "_normal_0", assetName + "_mouseOver_0", assetName + "_pressed_0", assetName + "_disabled_0");
        }

        private static ImageButton CreateMiniMapButton(string name)
        {
            const string assetPrefix = "UIMap_img_MiniMap_";
            string assetName = assetPrefix + name;
            return CreateImageButton(assetName + "_normal_0", assetName + "_mouseOver_0", assetName + "_pressed_0", assetName + "_disabled_0");
        }

        private static ImageButton CreateWorldMapInfoButton(string name)
        {
            const string assetPrefix = "UIMap_img_WorldMap_mapInfo_button_";
            string assetName = assetPrefix + name;
            return CreateImageButton(assetName + "_normal_0", assetName + "_mouseOver_0", assetName + "_pressed_0", assetName + "_disabled_0");
        }

        private static ImageButton CreateImageButton(string normalAsset, string hoverAsset, string pressedAsset, string disabledAsset)
        {
            var normal = LoadImage(normalAsset);
            var hover = LoadImage(hoverAsset);
            var pressed = LoadImage(pressedAsset);
            var button = new ImageButton
            {
                Style = ImageButtonStyle.CreateImageButtonStyle(),
                ClickMode = ClickMode.Release,
                Width = normal.Texture.Width,
                Height = normal.Texture.Height,
                ImageNormal = normal,
                ImageHover = hover,
                ImagePressed = pressed,
                ImageDisabled = LoadImage(disabledAsset),
            };

            button.IsEnabledChanged += (_, _) =>
            {
                button.ImageNormal = button.IsEnabled ? normal : button.ImageDisabled;
                button.ImageHover = button.IsEnabled ? hover : button.ImageDisabled;
                button.ImagePressed = button.IsEnabled ? pressed : button.ImageDisabled;
            };
            return button;
        }

        private static BitmapImage LoadImage(string assetName)
        {
            return new BitmapImage { Texture = Engine.Instance.AssetManager.LoadTexture(null, assetName) };
        }

        private static Setter[] CreateButtonSetters(float width, float height,
            string normalAsset, string mouseOverAsset, string pressedAsset, string disabledAsset)
        {
            return new Setter[]
            {
                new Setter(UIElement.WidthProperty, width),
                new Setter(UIElement.HeightProperty, height),
                new Setter(ImageButton.ImageNormalProperty, new BitmapImage(){ TextureAsset=normalAsset }),
                new Setter(ImageButton.ImageHoverProperty, new BitmapImage(){ TextureAsset=mouseOverAsset }),
                new Setter(ImageButton.ImagePressedProperty, new BitmapImage(){ TextureAsset=pressedAsset }),
                new Setter(ImageButton.ImageDisabledProperty, new BitmapImage(){ TextureAsset=disabledAsset }),
            };
        }
    }
}
