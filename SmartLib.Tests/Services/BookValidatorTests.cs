using BusinessLogic.Services;
using SmartLib.Tests.TestData;
using static SmartLib.Tests.TestData.BookManagementTestData;

namespace SmartLib.Tests.Services
{
    // Правила нової книги збігаються з DOMAIN і CHECK у schema.sql
    [Trait("Category", "Unit")]
    public class BookValidatorTests
    {
        [Fact]
        public void Validate_ValidRequest_ReturnsNoErrors()
        {
            Assert.Empty(BookValidator.Validate(ValidRequest()));
        }

        [Theory]
        [MemberData(nameof(BoundaryValidRequests), MemberType = typeof(BookManagementTestData))]
        public void Validate_BoundaryValues_AreAccepted(NewBookRequest request)
        {
            Assert.Empty(BookValidator.Validate(request));
        }

        [Theory]
        [MemberData(nameof(InvalidRequests), MemberType = typeof(BookManagementTestData))]
        public void Validate_InvalidField_ReturnsErrorForThatField(NewBookRequest request, string expectedField)
        {
            var error = Assert.Single(BookValidator.Validate(request));
            Assert.StartsWith(expectedField, error);
        }

        [Fact]
        public void CleanNames_RemovesBlanksAndCaseInsensitiveDuplicates()
        {
            var names = BookValidator.CleanNames([" Леся Українка ", "", "леся українка", "Іван Франко"]);

            Assert.Equal(["Леся Українка", "Іван Франко"], names);
        }
    }
}
