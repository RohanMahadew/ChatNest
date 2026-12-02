$.validator.addMethod("nospace",
    function (value, element, parameters) {
        // If it's empty, let [Required] handle it.
        if (!value) {
            return true;
        }

        return !value.includes(' ');
    }
);

// Wire the unobtrusive adapter
$.validator.unobtrusive.adapters.add("nospace", [], function (options) {
    options.rules.nospace = {};
    options.messages["nospace"] = options.message;
});