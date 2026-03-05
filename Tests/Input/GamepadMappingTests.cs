using Xunit;
using TinyMesh.Input;

namespace TinyMesh.Tests.Input
{
    public class GamepadMappingTests
    {
        #region Constant Tests

        [Fact]
        public void StickDeadZone_ShouldBe_0_15()
        {
            Assert.Equal(0.15f, GamepadMapping.StickDeadZone);
        }

        [Fact]
        public void OrbitSensitivity_ShouldBe_2_5()
        {
            Assert.Equal(2.5f, GamepadMapping.OrbitSensitivity);
        }

        [Fact]
        public void PanSensitivity_ShouldBe_0_15()
        {
            Assert.Equal(0.15f, GamepadMapping.PanSensitivity);
        }

        [Fact]
        public void ZoomSensitivity_ShouldBe_0_3()
        {
            Assert.Equal(0.3f, GamepadMapping.ZoomSensitivity);
        }

        #endregion

        #region ApplyDeadZone - Within Dead Zone Tests

        [Theory]
        [InlineData(0.0f)]
        [InlineData(0.1f)]
        [InlineData(-0.1f)]
        public void ApplyDeadZone_WithValueWithinDeadZone_ReturnsZero(float value)
        {
            // Arrange & Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.Equal(0f, result);
        }

        #endregion

        #region ApplyDeadZone - Dead Zone Boundary Tests

        [Theory]
        [InlineData(0.15f)]
        [InlineData(-0.15f)]
        public void ApplyDeadZone_AtDeadZoneBoundary_ReturnsZero(float value)
        {
            // Arrange & Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.Equal(0f, result);
        }

        #endregion

        #region ApplyDeadZone - Just Above Dead Zone Tests

        [Fact]
        public void ApplyDeadZone_WithSmallValueJustAboveDeadZone_ReturnsSmallPositiveValue()
        {
            // Arrange
            float value = 0.16f;
            float expected = (0.16f - 0.15f) / (1f - 0.15f); // = 0.01 / 0.85 ≈ 0.0117647f

            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.True(result > 0f);
            Assert.Equal(expected, result, 5);
        }

        [Fact]
        public void ApplyDeadZone_WithSmallValueJustAboveDeadZoneNegative_ReturnsSmallNegativeValue()
        {
            // Arrange
            float value = -0.16f;
            float expected = -((0.16f - 0.15f) / (1f - 0.15f)); // ≈ -0.0117647f

            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.True(result < 0f);
            Assert.Equal(expected, result, 5);
        }

        #endregion

        #region ApplyDeadZone - Mid-Range Value Tests

        [Fact]
        public void ApplyDeadZone_WithPositiveValueAtMidRange_ReturnsCorrectRemappedValue()
        {
            // Arrange
            float value = 0.5f;
            // Formula: sign * (abs(value) - StickDeadZone) / (1 - StickDeadZone)
            // = 1 * (0.5 - 0.15) / (1 - 0.15)
            // = 0.35 / 0.85 ≈ 0.411764f
            float expected = (0.5f - 0.15f) / (1f - 0.15f);

            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.Equal(expected, result, 5);
            Assert.InRange(result, 0.4f, 0.42f);
        }

        [Fact]
        public void ApplyDeadZone_WithNegativeValueAtMidRange_ReturnsCorrectRemappedValue()
        {
            // Arrange
            float value = -0.5f;
            // Formula: sign * (abs(value) - StickDeadZone) / (1 - StickDeadZone)
            // = -1 * (0.5 - 0.15) / (1 - 0.15)
            // = -0.35 / 0.85 ≈ -0.411764f
            float expected = -((0.5f - 0.15f) / (1f - 0.15f));

            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.Equal(expected, result, 5);
            Assert.InRange(result, -0.42f, -0.4f);
        }

        #endregion

        #region ApplyDeadZone - Maximum Value Tests

        [Fact]
        public void ApplyDeadZone_WithMaximumPositiveValue_ReturnsOne()
        {
            // Arrange
            float value = 1.0f;
            // Formula: (1.0 - 0.15) / (1 - 0.15) = 0.85 / 0.85 = 1.0

            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.Equal(1.0f, result);
        }

        [Fact]
        public void ApplyDeadZone_WithMaximumNegativeValue_ReturnsNegativeOne()
        {
            // Arrange
            float value = -1.0f;
            // Formula: -(1.0 - 0.15) / (1 - 0.15) = -0.85 / 0.85 = -1.0

            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.Equal(-1.0f, result);
        }

        #endregion

        #region ApplyDeadZone - Sign Preservation Tests

        [Theory]
        [InlineData(0.2f)]
        [InlineData(0.5f)]
        [InlineData(0.8f)]
        public void ApplyDeadZone_WithPositiveValue_ReturnsPositiveResult(float value)
        {
            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.True(result >= 0f, $"Expected positive result for input {value}, but got {result}");
        }

        [Theory]
        [InlineData(-0.2f)]
        [InlineData(-0.5f)]
        [InlineData(-0.8f)]
        public void ApplyDeadZone_WithNegativeValue_ReturnsNegativeResult(float value)
        {
            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.True(result <= 0f, $"Expected negative result for input {value}, but got {result}");
        }

        #endregion

        #region ApplyDeadZone - Output Range Tests

        [Theory]
        [InlineData(0.2f)]
        [InlineData(0.3f)]
        [InlineData(0.5f)]
        [InlineData(0.7f)]
        [InlineData(0.9f)]
        [InlineData(1.0f)]
        public void ApplyDeadZone_WithValidPositiveInput_OutputRangeIsZeroToOne(float value)
        {
            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.InRange(result, 0f, 1.0f);
        }

        [Theory]
        [InlineData(-0.2f)]
        [InlineData(-0.3f)]
        [InlineData(-0.5f)]
        [InlineData(-0.7f)]
        [InlineData(-0.9f)]
        [InlineData(-1.0f)]
        public void ApplyDeadZone_WithValidNegativeInput_OutputRangeIsNegativeOneToZero(float value)
        {
            // Act
            float result = GamepadMapping.ApplyDeadZone(value);

            // Assert
            Assert.InRange(result, -1.0f, 0f);
        }

        #endregion
    }
}
