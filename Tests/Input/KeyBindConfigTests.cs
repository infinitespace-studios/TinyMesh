using System;
using System.IO;
using Xunit;
using Microsoft.Xna.Framework.Input;
using TinyMesh.Input;

namespace TinyMesh.Tests.Input
{
    public class KeyBindConfigTests
    {
        [Fact]
        public void Constructor_SetsKeyboardDefaults()
        {
            // Arrange & Act
            var config = new KeyBindConfig();

            // Assert
            Assert.NotNull(config.KeyboardBindings);
            Assert.Equal(Keys.G, config.KeyboardBindings["Grab"]);
            Assert.Equal(Keys.R, config.KeyboardBindings["Rotate"]);
            Assert.Equal(Keys.S, config.KeyboardBindings["Scale"]);
        }

        [Fact]
        public void Constructor_SetsGamepadDefaults()
        {
            // Arrange & Act
            var config = new KeyBindConfig();

            // Assert
            Assert.NotNull(config.GamepadBindings);
            Assert.Equal(Buttons.A, config.GamepadBindings["Confirm"]);
            Assert.Equal(Buttons.B, config.GamepadBindings["Cancel"]);
        }

        [Fact]
        public void SetDefaults_ResetsAfterModification()
        {
            // Arrange
            var config = new KeyBindConfig();
            config.KeyboardBindings["Grab"] = Keys.X;
            config.GamepadBindings["Confirm"] = Buttons.X;

            // Act
            config.SetDefaults();

            // Assert
            Assert.Equal(Keys.G, config.KeyboardBindings["Grab"]);
            Assert.Equal(Buttons.A, config.GamepadBindings["Confirm"]);
        }

        [Fact]
        public void SaveToFile_CreatesValidJsonFile()
        {
            // Arrange
            var config = new KeyBindConfig();
            var tempPath = Path.GetTempFileName();

            try
            {
                // Act
                config.SaveToFile(tempPath);

                // Assert
                Assert.True(File.Exists(tempPath));
                var content = File.ReadAllText(tempPath);
                Assert.NotEmpty(content);
                // Check that it contains JSON structure markers
                Assert.Contains("{", content);
                Assert.Contains("}", content);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        [Fact]
        public void LoadFromFile_RestoresSavedBindings_RoundTrip()
        {
            // Arrange
            var originalConfig = new KeyBindConfig();
            originalConfig.KeyboardBindings["Grab"] = Keys.X;
            originalConfig.GamepadBindings["Confirm"] = Buttons.Y;
            var tempPath = Path.GetTempFileName();

            try
            {
                // Act
                originalConfig.SaveToFile(tempPath);
                var loadedConfig = new KeyBindConfig();
                loadedConfig.LoadFromFile(tempPath);

                // Assert
                Assert.Equal(originalConfig.KeyboardBindings["Grab"], loadedConfig.KeyboardBindings["Grab"]);
                Assert.Equal(originalConfig.GamepadBindings["Confirm"], loadedConfig.GamepadBindings["Confirm"]);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        [Fact]
        public void LoadFromFile_WithMissingFile_DoesNotCrash()
        {
            // Arrange
            var config = new KeyBindConfig();
            var nonExistentPath = Path.Combine(Path.GetTempPath(), "nonexistent_" + Guid.NewGuid().ToString() + ".json");

            // Act & Assert (should not throw)
            config.LoadFromFile(nonExistentPath);

            // Verify bindings are still intact (set to defaults from constructor)
            Assert.Equal(Keys.G, config.KeyboardBindings["Grab"]);
            Assert.Equal(Buttons.A, config.GamepadBindings["Confirm"]);
        }

        [Fact]
        public void LoadFromFile_SkipsInvalidEnumValues_Gracefully()
        {
            // Arrange
            var tempPath = Path.GetTempFileName();

            try
            {
                // Write a JSON file with invalid enum values
                var invalidJson = @"{
                    ""Keyboard"": {
                        ""Grab"": ""InvalidKeyName"",
                        ""Rotate"": ""R""
                    },
                    ""Gamepad"": {
                        ""Confirm"": ""InvalidButtonName"",
                        ""Cancel"": ""B""
                    }
                }";
                File.WriteAllText(tempPath, invalidJson);

                var config = new KeyBindConfig();

                // Act & Assert (should not throw)
                config.LoadFromFile(tempPath);

                // Valid values should be loaded, invalid ones skipped
                Assert.Equal(Keys.R, config.KeyboardBindings["Rotate"]);
                Assert.Equal(Buttons.B, config.GamepadBindings["Cancel"]);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        [Fact]
        public void SaveToFile_LoadFromFile_PreservesAllKeyboardBindings()
        {
            // Arrange
            var config = new KeyBindConfig();
            // Modify all keyboard bindings
            var keysToTest = new[] { Keys.A, Keys.B, Keys.C, Keys.D, Keys.E };
            var bindingNames = new[] { "Grab", "Rotate", "Scale", "Move", "Jump" };

            for (int i = 0; i < keysToTest.Length && i < bindingNames.Length; i++)
            {
                config.KeyboardBindings[bindingNames[i]] = keysToTest[i];
            }

            var tempPath = Path.GetTempFileName();

            try
            {
                // Act
                config.SaveToFile(tempPath);
                var loadedConfig = new KeyBindConfig();
                loadedConfig.LoadFromFile(tempPath);

                // Assert
                for (int i = 0; i < keysToTest.Length && i < bindingNames.Length; i++)
                {
                    Assert.Equal(keysToTest[i], loadedConfig.KeyboardBindings[bindingNames[i]]);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        [Fact]
        public void SaveToFile_LoadFromFile_PreservesAllGamepadBindings()
        {
            // Arrange
            var config = new KeyBindConfig();
            // Modify all gamepad bindings
            var buttonsToTest = new[] { Buttons.A, Buttons.B, Buttons.X, Buttons.Y };
            var bindingNames = new[] { "Confirm", "Cancel", "Menu", "Action" };

            for (int i = 0; i < buttonsToTest.Length && i < bindingNames.Length; i++)
            {
                config.GamepadBindings[bindingNames[i]] = buttonsToTest[i];
            }

            var tempPath = Path.GetTempFileName();

            try
            {
                // Act
                config.SaveToFile(tempPath);
                var loadedConfig = new KeyBindConfig();
                loadedConfig.LoadFromFile(tempPath);

                // Assert
                for (int i = 0; i < buttonsToTest.Length && i < bindingNames.Length; i++)
                {
                    Assert.Equal(buttonsToTest[i], loadedConfig.GamepadBindings[bindingNames[i]]);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
    }
}
